/* =====================================================================
   Data Mining — 1. ПІДГОТОВКА ДАНИХ
   База: EEA_Industrial_DW_1f, схема [dm]

   Джерело: робоча пам'ять експертної системи (es.Assessment_Case, es.Case_Fact),
   тому перед запуском має бути виконано EXEC es.usp_RunInference.

   Результат:
     dm.KeyPollutant  — 15 забруднювачів з найбільшою кількістю спостережень
     dm.CaseFeatures  — ознаки для кожного випадку (підприємство × забруднювач × рік)
     dm.TreeCases     — навчальна вибірка для дерева рішень
                        (ціль — рівень динаміки НАСТУПНОГО року)
     dm.ClusterCases  — профілі підприємств для кластеризації

   Дискретні ознаки мають ті самі коди, що й факти експертної системи,
   щоб гілки дерева можна було перенести в базу знань без перекодування.
   ===================================================================== */

USE EEA_Industrial_DW_1f;
GO

IF SCHEMA_ID('dm') IS NULL EXEC('CREATE SCHEMA dm');
GO

DROP TABLE IF EXISTS dm.ClusterCases;
DROP TABLE IF EXISTS dm.TreeCases;
DROP TABLE IF EXISTS dm.CaseFeatures;
DROP TABLE IF EXISTS dm.KeyPollutant;
GO

/* ---------- 1. Ключові забруднювачі: 15 найчастіших ---------- */
SELECT TOP (15) c.Pollutant_SK, c.PollutantCode, p.PollutantName, COUNT(*) AS Cases
INTO dm.KeyPollutant
FROM es.Assessment_Case c
JOIN dbo.Dim_Pollutant p ON p.Pollutant_SK = c.Pollutant_SK
GROUP BY c.Pollutant_SK, c.PollutantCode, p.PollutantName
ORDER BY COUNT(*) DESC;

/* ---------- 2. Переважний метод визначення викиду (M / C / E) ---------- */
IF OBJECT_ID('tempdb..#method') IS NOT NULL DROP TABLE #method;

WITH m AS (
    SELECT fp.Facility_SK, fp.Pollutant_SK, d.[Year], mt.MethodTypeCode,
           SUM(fp.Quantity_KG) AS Q
    FROM dbo.Fact_Pollutant_Releases fp
    JOIN dbo.Dim_Medium md ON md.Medium_SK = fp.Medium_SK AND md.FlowType = N'Release'
    JOIN dbo.Dim_Date   d  ON d.Date_SK    = fp.Date_SK
    JOIN dbo.Dim_Method mt ON mt.Method_SK = fp.Method_SK
    GROUP BY fp.Facility_SK, fp.Pollutant_SK, d.[Year], mt.MethodTypeCode
),
r AS (
    SELECT *, ROW_NUMBER() OVER (PARTITION BY Facility_SK, Pollutant_SK, [Year]
                                 ORDER BY Q DESC, MethodTypeCode) AS rn
    FROM m
)
SELECT Facility_SK, Pollutant_SK, [Year], MethodTypeCode
INTO #method
FROM r
WHERE rn = 1;

CREATE CLUSTERED INDEX IX_method ON #method (Facility_SK, Pollutant_SK, [Year]);

/* ---------- 3. Ознаки кожного випадку ---------- */
WITH lv AS (
    SELECT Case_ID,
           MAX(CASE WHEN FactCode = N'TREND_LEVEL'    THEN FactValue END) AS TrendLevel,
           MAX(CASE WHEN FactCode = N'CONTRIB_LEVEL'  THEN FactValue END) AS ContribLevel,
           MAX(CASE WHEN FactCode = N'ACCIDENT_LEVEL' THEN FactValue END) AS AccidentLevel
    FROM es.Case_Fact
    WHERE FactCode IN (N'TREND_LEVEL', N'CONTRIB_LEVEL', N'ACCIDENT_LEVEL')
    GROUP BY Case_ID
),
f AS (
    SELECT c.Case_ID, c.Facility_SK, c.Pollutant_SK, c.[Year],
           c.SectorCode, c.ActivityCode, c.CountryCode, c.PollutantCode,
           c.Release_KG, c.TrendIndex, c.AccidentalShare, c.ContributionShare, c.GroupFacilities,
           -- розмір: квінтиль у межах забруднювача і року (кілограми різних речовин не порівнюються)
           NTILE(5) OVER (PARTITION BY c.Pollutant_SK, c.[Year] ORDER BY c.Release_KG) AS SizeQuintile,
           -- кількість років звітності до поточного включно
           COUNT(*) OVER (PARTITION BY c.Facility_SK, c.Pollutant_SK ORDER BY c.[Year]
                          ROWS UNBOUNDED PRECEDING) AS HistoryYears,
           ISNULL(mt.MethodTypeCode, N'UNK')  AS MethodType,
           ISNULL(lv.TrendLevel,    N'UNKNOWN') AS TrendLevel,
           ISNULL(lv.ContribLevel,  N'UNKNOWN') AS ContribLevel,
           ISNULL(lv.AccidentLevel, N'NONE')    AS AccidentLevel,
           r.DataCheckRequired
    FROM es.Assessment_Case c
    JOIN es.Assessment_Result r ON r.Case_ID = c.Case_ID
    LEFT JOIN #method mt ON mt.Facility_SK = c.Facility_SK AND mt.Pollutant_SK = c.Pollutant_SK AND mt.[Year] = c.[Year]
    LEFT JOIN lv ON lv.Case_ID = c.Case_ID
)
SELECT *,
       CHOOSE(SizeQuintile, N'XS', N'S', N'M', N'L', N'XL') AS SizeClass,
       CASE WHEN HistoryYears <= 2 THEN N'H1_2'
            WHEN HistoryYears <= 5 THEN N'H3_5'
            ELSE N'H6P' END                                  AS HistoryBand,
       CASE WHEN GroupFacilities = 1   THEN N'G1'
            WHEN GroupFacilities <= 5  THEN N'G2_5'
            WHEN GroupFacilities <= 20 THEN N'G6_20'
            ELSE N'G21P' END                                 AS GroupBand
INTO dm.CaseFeatures
FROM f;

CREATE UNIQUE CLUSTERED INDEX IX_CaseFeatures ON dm.CaseFeatures (Facility_SK, Pollutant_SK, [Year]);

/* ---------- 4. Вибірка для дерева рішень ----------
   Випадок = підприємство × ключовий забруднювач × рік t.
   Ціль    = рівень динаміки в році t+1.
   Виключено випадки з підозрілими даними (правила A01/A02) у t або t+1.   */
SELECT cur.Case_ID,
       cur.Facility_SK, cur.Pollutant_SK, cur.[Year],
       cur.SectorCode, cur.ActivityCode, cur.CountryCode, cur.PollutantCode,
       cur.SizeClass, cur.MethodType, cur.HistoryBand, cur.GroupBand,
       cur.TrendLevel, cur.ContribLevel, cur.AccidentLevel,
       CAST(CASE WHEN cur.TrendIndex > 3 THEN 3 ELSE cur.TrendIndex END AS FLOAT) AS TrendIndex,
       nxt.TrendLevel AS NextTrendLevel
INTO dm.TreeCases
FROM dm.CaseFeatures cur
JOIN dm.CaseFeatures nxt
  ON nxt.Facility_SK  = cur.Facility_SK
 AND nxt.Pollutant_SK = cur.Pollutant_SK
 AND nxt.[Year]       = cur.[Year] + 1
WHERE cur.Pollutant_SK IN (SELECT Pollutant_SK FROM dm.KeyPollutant)
  AND nxt.TrendLevel <> N'UNKNOWN'
  AND cur.DataCheckRequired = 0
  AND nxt.DataCheckRequired = 0;

ALTER TABLE dm.TreeCases ADD CONSTRAINT PK_TreeCases PRIMARY KEY (Case_ID);

/* ---------- 5. Профілі підприємств для кластеризації ----------
   Усі ознаки відносні (частки, квінтилі), тому різні забруднювачі можна поєднувати. */
SELECT cf.Facility_SK,
       MAX(cf.SectorCode)                    AS SectorCode,
       MAX(cf.CountryCode)                   AS CountryCode,      -- для опису, не як вхід моделі
       COUNT(*)                              AS Cases,
       COUNT(DISTINCT cf.Pollutant_SK)       AS PollutantsCount,
       COUNT(DISTINCT cf.[Year])             AS YearsReported,
       AVG(CAST(cf.SizeQuintile AS FLOAT))   AS AvgSizeQuintile,
       SUM(CASE WHEN cf.TrendLevel = N'INCREASE' THEN 1.0 ELSE 0 END)
           / NULLIF(SUM(CASE WHEN cf.TrendLevel <> N'UNKNOWN' THEN 1 ELSE 0 END), 0) AS ShareIncrease,
       SUM(CASE WHEN cf.TrendLevel = N'DECREASE' THEN 1.0 ELSE 0 END)
           / NULLIF(SUM(CASE WHEN cf.TrendLevel <> N'UNKNOWN' THEN 1 ELSE 0 END), 0) AS ShareDecrease,
       STDEV(CASE WHEN cf.TrendIndex IS NULL THEN NULL
                  WHEN cf.TrendIndex < 0.1  THEN LOG(0.1)
                  WHEN cf.TrendIndex > 10   THEN LOG(10)
                  ELSE LOG(cf.TrendIndex) END) AS Volatility,
       AVG(CASE WHEN cf.ContribLevel = N'KEY'  THEN 1.0 ELSE 0 END)          AS ShareKeySource,
       AVG(CASE WHEN cf.AccidentalShare > 0    THEN 1.0 ELSE 0 END)          AS ShareAccident,
       AVG(CASE WHEN cf.MethodType = N'M'      THEN 1.0 ELSE 0 END)          AS ShareMeasured
INTO dm.ClusterCases
FROM dm.CaseFeatures cf
WHERE cf.DataCheckRequired = 0
GROUP BY cf.Facility_SK
HAVING COUNT(*) >= 5
   AND SUM(CASE WHEN cf.TrendLevel <> N'UNKNOWN' THEN 1 ELSE 0 END) >= 3;

ALTER TABLE dm.ClusterCases ADD CONSTRAINT PK_ClusterCases PRIMARY KEY (Facility_SK);
GO

/* =============================== ПЕРЕВІРКА =============================== */

-- Ключові забруднювачі
SELECT * FROM dm.KeyPollutant ORDER BY Cases DESC;

-- Розмір вибірок
SELECT N'CaseFeatures' AS TableName, COUNT(*) AS Rows_ FROM dm.CaseFeatures
UNION ALL SELECT N'TreeCases',    COUNT(*) FROM dm.TreeCases
UNION ALL SELECT N'ClusterCases', COUNT(*) FROM dm.ClusterCases;

-- Розподіл цільової змінної дерева
SELECT NextTrendLevel, COUNT(*) AS Cases,
       CAST(COUNT(*) * 100.0 / SUM(COUNT(*)) OVER () AS DECIMAL(5,1)) AS Pct
FROM dm.TreeCases
GROUP BY NextTrendLevel;

-- Зв'язок поточної і наступної динаміки (базова перевірка інформативності)
SELECT TrendLevel AS CurrentTrend, NextTrendLevel, COUNT(*) AS Cases
FROM dm.TreeCases
GROUP BY TrendLevel, NextTrendLevel
ORDER BY TrendLevel, NextTrendLevel;

-- Описова статистика профілів підприємств
SELECT AVG(ShareIncrease) AS AvgShareIncrease, AVG(ShareDecrease) AS AvgShareDecrease,
       AVG(Volatility)    AS AvgVolatility,    AVG(ShareKeySource) AS AvgShareKey,
       AVG(ShareAccident) AS AvgShareAccident, AVG(ShareMeasured)  AS AvgShareMeasured,
       AVG(AvgSizeQuintile) AS AvgSize,        AVG(CAST(PollutantsCount AS FLOAT)) AS AvgPollutants
FROM dm.ClusterCases;
