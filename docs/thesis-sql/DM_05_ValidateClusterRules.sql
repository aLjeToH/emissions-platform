/* =====================================================================
   Data Mining — 5. ПЕРЕВІРКА ПРАВИЛ НА ОСНОВІ КЛАСТЕРІВ

   Кожне правило перевіряється як статистична гіпотеза:
   чи відрізняється ймовірність події в НАСТУПНОМУ році для підприємств кластера
   від решти підприємств за однакових поточних умов.

   Перевірка: z-тест для двох часток.
     |z| >= 1.96 — різниця значуща на рівні 5%
     |z| >= 3.29 — різниця значуща на рівні 0.1%
   Lift = ймовірність у кластері / ймовірність у решти.

   Обмеження: кластери побудовано за весь період 2007–2022, тому перевірка
   не є повністю «сліпою» щодо майбутнього (див. пояснення в роботі).
   ===================================================================== */

USE EEA_Industrial_DW_1f;
GO
SET NOCOUNT ON;

IF OBJECT_ID('tempdb..#t') IS NOT NULL DROP TABLE #t;
CREATE TABLE #t (
    TestCode   NVARCHAR(20)  NOT NULL,
    Hypothesis NVARCHAR(300) NOT NULL,
    Grp        NCHAR(1)      NOT NULL,     -- A — кластер правила, B — решта підприємств
    GroupName  NVARCHAR(50)  NOT NULL,
    N          INT           NOT NULL,     -- кількість спостережень
    X          INT           NOT NULL      -- кількість подій
);

/* ---------- Пари «рік t → рік t+1» на рівні випадків ---------- */
IF OBJECT_ID('tempdb..#pairs') IS NOT NULL DROP TABLE #pairs;
SELECT cur.Facility_SK, cur.Pollutant_SK, cur.[Year],
       fc.ClusterCode,
       cur.TrendLevel   AS TrendNow,
       cur.ContribLevel AS ContribNow,
       nxt.TrendLevel   AS TrendNext
INTO #pairs
FROM dm.CaseFeatures cur
JOIN dm.CaseFeatures nxt
  ON nxt.Facility_SK = cur.Facility_SK AND nxt.Pollutant_SK = cur.Pollutant_SK AND nxt.[Year] = cur.[Year] + 1
JOIN dm.FacilityCluster fc ON fc.Facility_SK = cur.Facility_SK
WHERE cur.DataCheckRequired = 0 AND nxt.DataCheckRequired = 0
  AND nxt.TrendLevel <> N'UNKNOWN';

/* ---------- CL7: систематична аварійність ----------
   Рівень підприємство × рік: чи були аварійні викиди хоч з одного забруднювача.
   Гіпотеза: у K7 аварія наступного року ймовірніша, ніж у решти,
   навіть якщо цього року аварій не було.                                  */
IF OBJECT_ID('tempdb..#fy') IS NOT NULL DROP TABLE #fy;
SELECT c.Facility_SK, c.[Year],
       MAX(CASE WHEN c.AccidentalShare > 0 THEN 1 ELSE 0 END) AS Acc
INTO #fy
FROM es.Assessment_Case c
GROUP BY c.Facility_SK, c.[Year];

WITH fp AS (
    SELECT f.Facility_SK, f.Acc AS AccNow, n.Acc AS AccNext, fc.ClusterCode
    FROM #fy f
    JOIN #fy n ON n.Facility_SK = f.Facility_SK AND n.[Year] = f.[Year] + 1
    JOIN dm.FacilityCluster fc ON fc.Facility_SK = f.Facility_SK
)
INSERT INTO #t
SELECT N'CL7', N'Аварія наступного року (усі випадки)',
       CASE WHEN ClusterCode = N'K7' THEN N'A' ELSE N'B' END,
       CASE WHEN ClusterCode = N'K7' THEN N'K7' ELSE N'Інші кластери' END,
       COUNT(*), SUM(AccNext)
FROM fp GROUP BY CASE WHEN ClusterCode = N'K7' THEN N'A' ELSE N'B' END,
                 CASE WHEN ClusterCode = N'K7' THEN N'K7' ELSE N'Інші кластери' END
UNION ALL
SELECT N'CL7*', N'Аварія наступного року, якщо цього року аварій НЕ було',
       CASE WHEN ClusterCode = N'K7' THEN N'A' ELSE N'B' END,
       CASE WHEN ClusterCode = N'K7' THEN N'K7' ELSE N'Інші кластери' END,
       COUNT(*), SUM(AccNext)
FROM fp WHERE AccNow = 0
GROUP BY CASE WHEN ClusterCode = N'K7' THEN N'A' ELSE N'B' END,
         CASE WHEN ClusterCode = N'K7' THEN N'K7' ELSE N'Інші кластери' END;

/* ---------- CL4: стійке зростання ----------
   Гіпотеза: у K4 після зростання (не рядове джерело) зростання триває частіше. */
INSERT INTO #t
SELECT N'CL4', N'Зростання наступного року після зростання (значне/ключове джерело)',
       CASE WHEN ClusterCode = N'K4' THEN N'A' ELSE N'B' END,
       CASE WHEN ClusterCode = N'K4' THEN N'K4' ELSE N'Інші кластери' END,
       COUNT(*), SUM(CASE WHEN TrendNext = N'INCREASE' THEN 1 ELSE 0 END)
FROM #pairs
WHERE TrendNow = N'INCREASE' AND ContribNow IN (N'SIGNIFICANT', N'KEY')
GROUP BY CASE WHEN ClusterCode = N'K4' THEN N'A' ELSE N'B' END,
         CASE WHEN ClusterCode = N'K4' THEN N'K4' ELSE N'Інші кластери' END;

/* ---------- CL3: зростання нетипове для стабільних ----------
   Гіпотеза: у K3 після зростання зростання триває РІДШЕ (це разове відхилення). */
INSERT INTO #t
SELECT N'CL3', N'Зростання наступного року після зростання',
       CASE WHEN ClusterCode = N'K3' THEN N'A' ELSE N'B' END,
       CASE WHEN ClusterCode = N'K3' THEN N'K3' ELSE N'Інші кластери' END,
       COUNT(*), SUM(CASE WHEN TrendNext = N'INCREASE' THEN 1 ELSE 0 END)
FROM #pairs
WHERE TrendNow = N'INCREASE'
GROUP BY CASE WHEN ClusterCode = N'K3' THEN N'A' ELSE N'B' END,
         CASE WHEN ClusterCode = N'K3' THEN N'K3' ELSE N'Інші кластери' END;

/* ---------- CL5: стійке зниження ----------
   Гіпотеза: у K5 після зниження зниження триває частіше.                 */
INSERT INTO #t
SELECT N'CL5', N'Зниження наступного року після зниження',
       CASE WHEN ClusterCode = N'K5' THEN N'A' ELSE N'B' END,
       CASE WHEN ClusterCode = N'K5' THEN N'K5' ELSE N'Інші кластери' END,
       COUNT(*), SUM(CASE WHEN TrendNext = N'DECREASE' THEN 1 ELSE 0 END)
FROM #pairs
WHERE TrendNow = N'DECREASE'
GROUP BY CASE WHEN ClusterCode = N'K5' THEN N'A' ELSE N'B' END,
         CASE WHEN ClusterCode = N'K5' THEN N'K5' ELSE N'Інші кластери' END;

/* ================= 1. Підсумок перевірки гіпотез ================= */
WITH w AS (
    SELECT TestCode, Hypothesis,
           MAX(CASE WHEN Grp = N'A' THEN GroupName END) AS ClusterGroup,
           MAX(CASE WHEN Grp = N'A' THEN N END) AS N_A, MAX(CASE WHEN Grp = N'A' THEN X END) AS X_A,
           MAX(CASE WHEN Grp = N'B' THEN N END) AS N_B, MAX(CASE WHEN Grp = N'B' THEN X END) AS X_B
    FROM #t GROUP BY TestCode, Hypothesis
),
s AS (
    SELECT *,
           X_A * 1.0 / N_A AS P_A,
           X_B * 1.0 / N_B AS P_B,
           (X_A + X_B) * 1.0 / (N_A + N_B) AS P_Pool
    FROM w
)
SELECT TestCode, Hypothesis, ClusterGroup,
       N_A                                   AS N_Cluster,
       CAST(P_A * 100 AS DECIMAL(6,1))       AS P_Cluster_pct,
       N_B                                   AS N_Others,
       CAST(P_B * 100 AS DECIMAL(6,1))       AS P_Others_pct,
       CAST(P_A / NULLIF(P_B, 0) AS DECIMAL(6,2)) AS Lift,
       CAST((P_A - P_B) / NULLIF(SQRT(P_Pool * (1 - P_Pool) * (1.0 / N_A + 1.0 / N_B)), 0) AS DECIMAL(8,2)) AS Z,
       CASE WHEN ABS((P_A - P_B) / NULLIF(SQRT(P_Pool * (1 - P_Pool) * (1.0 / N_A + 1.0 / N_B)), 0)) >= 3.29
                 THEN N'значуща (p < 0.001)'
            WHEN ABS((P_A - P_B) / NULLIF(SQRT(P_Pool * (1 - P_Pool) * (1.0 / N_A + 1.0 / N_B)), 0)) >= 1.96
                 THEN N'значуща (p < 0.05)'
            ELSE N'не значуща' END           AS Significance
FROM s
ORDER BY TestCode;

/* ================= 2. Повна картина: кластер × поточна динаміка → наступний рік ================= */
SELECT ClusterCode, TrendNow, COUNT(*) AS N,
       CAST(AVG(CASE WHEN TrendNext = N'DECREASE' THEN 100.0 ELSE 0 END) AS DECIMAL(5,1)) AS NextDecrease_pct,
       CAST(AVG(CASE WHEN TrendNext = N'STABLE'   THEN 100.0 ELSE 0 END) AS DECIMAL(5,1)) AS NextStable_pct,
       CAST(AVG(CASE WHEN TrendNext = N'INCREASE' THEN 100.0 ELSE 0 END) AS DECIMAL(5,1)) AS NextIncrease_pct
FROM #pairs
WHERE TrendNow IN (N'DECREASE', N'STABLE', N'INCREASE')
GROUP BY ClusterCode, TrendNow
ORDER BY ClusterCode, TrendNow;
