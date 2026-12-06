/* =====================================================================
   EEA_Industrial_DW_1f — ETL (v3)

   v2:
   1. Один рядок на INSPIRE ID для об'єктів, майданчиків, NACE (ROW_NUMBER).
   2. Одна класифікація методу на викид (без подвоєння кількостей),
      тип методу M/C/E з самого викиду.
   3. Довідники — один рядок на код.
   4. Об'єкти без майданчика не губляться (Site_SK = -1).
   5. Звірка сум джерело vs СД.

   v3:
   6. Activity розділено на Dim_Activity (Annex I + сектор) і
      Dim_EconomicActivity (NACE Rev.2).
   7. Виправлено скидання IDENTITY: перший згенерований ключ тепер 1,
      а не 0 (див. процедуру #ResetIdentity нижче).

   Тимчасові таблиці (#...) живуть до кінця сесії — виконувати скрипт
   повністю в одному вікні запиту.
   ===================================================================== */

USE EEA_Industrial_DW_1f;
GO
SET NOCOUNT ON;

/* ================== 0. ДОПОМІЖНА ПРОЦЕДУРА IDENTITY ==================
   Проблема v2: на щойно створеній таблиці явна вставка рядка -1 не
   змінює лічильник, і DBCC CHECKIDENT(..., RESEED, 0) робить наступний
   ключ = 0. Якщо ж у таблиці вже генерувалися ключі, той самий RESEED 0
   дає наступний ключ = 1.
   Рішення: скидати лічильник ЛИШЕ коли він уже використовувався
   (last_value IS NOT NULL). Інакше нова таблиця сама почне з seed = 1.
   ===================================================================== */
IF OBJECT_ID('tempdb..#ResetIdentity') IS NOT NULL DROP PROCEDURE #ResetIdentity;
GO
CREATE PROCEDURE #ResetIdentity @TableName SYSNAME
AS
BEGIN
    IF EXISTS (SELECT 1 FROM sys.identity_columns
               WHERE object_id = OBJECT_ID(@TableName) AND last_value IS NOT NULL)
        DBCC CHECKIDENT (@TableName, RESEED, 0) WITH NO_INFOMSGS;
END;
GO

/* ========================== 1. ОЧИЩЕННЯ ========================== */
PRINT '1. Cleaning old data...';

DELETE FROM dbo.Fact_Pollutant_Releases;
DELETE FROM dbo.Dim_Facility;
DELETE FROM dbo.Dim_Site;
DELETE FROM dbo.Dim_Medium;
DELETE FROM dbo.Dim_Method;
DELETE FROM dbo.Dim_Activity;
DELETE FROM dbo.Dim_EconomicActivity;
DELETE FROM dbo.Dim_Pollutant;
DELETE FROM dbo.Dim_Date;

EXEC #ResetIdentity 'dbo.Dim_Facility';
EXEC #ResetIdentity 'dbo.Dim_Site';
EXEC #ResetIdentity 'dbo.Dim_Medium';
EXEC #ResetIdentity 'dbo.Dim_Method';
EXEC #ResetIdentity 'dbo.Dim_Activity';
EXEC #ResetIdentity 'dbo.Dim_EconomicActivity';
EXEC #ResetIdentity 'dbo.Dim_Pollutant';
GO

/* ========================== 2. КАЛЕНДАР ========================== */
PRINT '2. Populating Calendar...';

DECLARE @StartDate DATE = '2007-01-01';
DECLARE @EndDate   DATE = '2022-12-31';

WITH DateSequence AS (
    SELECT @StartDate AS DateValue
    UNION ALL
    SELECT DATEADD(DAY, 1, DateValue) FROM DateSequence WHERE DateValue < @EndDate
)
INSERT INTO dbo.Dim_Date (Date_SK, FullDate, Year, Quarter, Month, DayOfMonth)
SELECT CAST(CONVERT(VARCHAR(8), DateValue, 112) AS INT),
       DateValue, YEAR(DateValue), DATEPART(QUARTER, DateValue), MONTH(DateValue), DAY(DateValue)
FROM DateSequence
OPTION (MAXRECURSION 0);
GO

/* ===================== 3. ПРОМІЖНІ НАБОРИ (staging) ===================== */
PRINT '3. Staging...';

-- 3.1 Об'єкти: один рядок на Facility_INSPIRE_ID (найновіший файл звітності)
IF OBJECT_ID('tempdb..#Facility') IS NOT NULL DROP TABLE #Facility;

SELECT Facility_INSPIRE_ID, Parent_Site_INSPIRE_ID, nameOfFeature, parentCompanyName,
       city, streetName,
       NULLIF(LTRIM(RTRIM(mainActivityCode)), '') AS mainActivityCode,
       mainActivityName
INTO #Facility
FROM (
    SELECT f.*,
           ROW_NUMBER() OVER (PARTITION BY f.Facility_INSPIRE_ID ORDER BY f.fileId_EUReg DESC) AS rn
    FROM EEA_Industrial.dbo.[2_ProductionFacility] f
    WHERE f.Facility_INSPIRE_ID IS NOT NULL
) x
WHERE rn = 1;

-- 3.2 NACE: один рядок на об'єкт (останній FunctionId)
IF OBJECT_ID('tempdb..#FacilityNace') IS NOT NULL DROP TABLE #FacilityNace;

SELECT Facility_INSPIRE_ID,
       NULLIF(LTRIM(RTRIM(NACEMainEconomicActivityCode)), '') AS NACEMainEconomicActivityCode,
       NACEMainEconomicActivityName
INTO #FacilityNace
FROM (
    SELECT n.*,
           ROW_NUMBER() OVER (PARTITION BY n.Facility_INSPIRE_ID ORDER BY n.FunctionId DESC) AS rn
    FROM EEA_Industrial.dbo.[2c_Function] n
    WHERE n.Facility_INSPIRE_ID IS NOT NULL
) x
WHERE rn = 1;

-- 3.3 Сектори E-PRTR Annex I (Регламент (EC) № 166/2006)
IF OBJECT_ID('tempdb..#Sector') IS NOT NULL DROP TABLE #Sector;

CREATE TABLE #Sector (SectorCode NVARCHAR(10) PRIMARY KEY, SectorName NVARCHAR(255) NOT NULL);
INSERT INTO #Sector (SectorCode, SectorName) VALUES
    (N'1', N'Energy sector'),
    (N'2', N'Production and processing of metals'),
    (N'3', N'Mineral industry'),
    (N'4', N'Chemical industry'),
    (N'5', N'Waste and wastewater management'),
    (N'6', N'Paper and wood production and processing'),
    (N'7', N'Intensive livestock production and aquaculture'),
    (N'8', N'Animal and vegetable products from the food and beverage sector'),
    (N'9', N'Other activities');

-- 3.4 Викиди (air / water / land): один рядок на викид + один метод
IF OBJECT_ID('tempdb..#Rel') IS NOT NULL DROP TABLE #Rel;

WITH mc AS (
    SELECT PollutantReleaseId, methodClassificationCode, methodClassificationName,
           ROW_NUMBER() OVER (PARTITION BY PollutantReleaseId
                              ORDER BY PollutantRelease_methodClassificationID) AS rn
    FROM EEA_Industrial.dbo.[2f1_PollutantRelease_MethodClassification]
)
SELECT r.Facility_INSPIRE_ID,
       r.reportingYear,
       r.pollutantCode,
       r.medium,
       r.totalPollutantQuantityKg,
       r.accidentalPollutantQuantityKG,
       ISNULL(NULLIF(LTRIM(RTRIM(r.methodCode)), ''), N'UNK')                 AS MethodTypeCode,
       ISNULL(r.methodName, N'Unknown')                                        AS MethodTypeName,
       ISNULL(mc.methodClassificationCode, N'NONE')                            AS MethodCode,
       ISNULL(mc.methodClassificationName, N'No additional classification')   AS MethodName
INTO #Rel
FROM EEA_Industrial.dbo.[2f_PollutantRelease] r
LEFT JOIN mc ON mc.PollutantReleaseId = r.PollutantReleaseId AND mc.rn = 1
WHERE r.pollutantCode <> 'CONFIDENTIAL'
  AND r.totalPollutantQuantityKg IS NOT NULL;

-- 3.5 Передачі зі стічними водами: один рядок на передачу + один метод
IF OBJECT_ID('tempdb..#Trf') IS NOT NULL DROP TABLE #Trf;

WITH mc AS (
    SELECT OffsitePollutantTransferId, methodClassificationCode, methodClassificationName,
           ROW_NUMBER() OVER (PARTITION BY OffsitePollutantTransferId
                              ORDER BY OffsitePollutantTransfer_methodClassificationID) AS rn
    FROM EEA_Industrial.dbo.[2g1_OffsitePollutantTransfer_MethodClassification]
)
SELECT t.Facility_INSPIRE_ID,
       t.reportingYear,
       t.pollutantCode,
       t.totalPollutantQuantityKg,
       ISNULL(NULLIF(LTRIM(RTRIM(t.methodCode)), ''), N'UNK')                 AS MethodTypeCode,
       ISNULL(t.methodName, N'Unknown')                                        AS MethodTypeName,
       ISNULL(mc.methodClassificationCode, N'NONE')                            AS MethodCode,
       ISNULL(mc.methodClassificationName, N'No additional classification')   AS MethodName
INTO #Trf
FROM EEA_Industrial.dbo.[2g_OffsitePollutantTransfer] t
LEFT JOIN mc ON mc.OffsitePollutantTransferId = t.OffsitePollutantTransferID AND mc.rn = 1
WHERE t.pollutantCode <> 'CONFIDENTIAL'
  AND t.totalPollutantQuantityKg IS NOT NULL;
GO

/* =========================== 4. ВИМІРИ =========================== */
PRINT '4. Populating Dimensions...';

-- 4.1 Dim_Medium
INSERT INTO dbo.Dim_Medium (MediumName, FlowType) VALUES
    (N'Air',        N'Release'),
    (N'Water',      N'Release'),
    (N'Land',       N'Release'),
    (N'Wastewater', N'Transfer');

-- 4.2 Dim_Method (ієрархія MethodType -> MethodCode)
SET IDENTITY_INSERT dbo.Dim_Method ON;
INSERT INTO dbo.Dim_Method (Method_SK, MethodTypeCode, MethodTypeName, MethodCode, MethodName)
VALUES (-1, N'UNK', N'Unknown', N'UNK', N'Unknown/Not Reported');
SET IDENTITY_INSERT dbo.Dim_Method OFF;
EXEC #ResetIdentity 'dbo.Dim_Method';

INSERT INTO dbo.Dim_Method (MethodTypeCode, MethodTypeName, MethodCode, MethodName)
SELECT MethodTypeCode, MAX(MethodTypeName), MethodCode, MAX(MethodName)
FROM (
    SELECT MethodTypeCode, MethodTypeName, MethodCode, MethodName FROM #Rel
    UNION ALL
    SELECT MethodTypeCode, MethodTypeName, MethodCode, MethodName FROM #Trf
) x
WHERE NOT (MethodTypeCode = N'UNK' AND MethodCode = N'UNK')
GROUP BY MethodTypeCode, MethodCode;

-- 4.3 Dim_Pollutant: один рядок на код
INSERT INTO dbo.Dim_Pollutant (PollutantCode, PollutantName)
SELECT pollutantCode, MAX(pollutantName)
FROM (
    SELECT DISTINCT pollutantCode, pollutantName FROM EEA_Industrial.dbo.[2f_PollutantRelease]
    UNION
    SELECT DISTINCT pollutantCode, pollutantName FROM EEA_Industrial.dbo.[2g_OffsitePollutantTransfer]
) x
WHERE pollutantCode IS NOT NULL
  AND pollutantCode <> 'CONFIDENTIAL'
GROUP BY pollutantCode;

-- 4.4 Dim_Activity: E-PRTR Annex I, один рядок на код + сектор
SET IDENTITY_INSERT dbo.Dim_Activity ON;
INSERT INTO dbo.Dim_Activity (Activity_SK, ClassificationScheme, SectorCode, SectorName, ActivityCode, ActivityName)
VALUES (-1, N'E-PRTR Annex I', N'N/A', N'Unknown sector', N'UNK', N'Unknown activity');
SET IDENTITY_INSERT dbo.Dim_Activity OFF;
EXEC #ResetIdentity 'dbo.Dim_Activity';

INSERT INTO dbo.Dim_Activity (ClassificationScheme, SectorCode, SectorName, ActivityCode, ActivityName)
SELECT N'E-PRTR Annex I',
       ISNULL(s.SectorCode, N'N/A'),
       ISNULL(s.SectorName, N'Unknown sector'),
       a.ActivityCode,
       a.ActivityName
FROM (
    SELECT mainActivityCode AS ActivityCode,
           MAX(mainActivityName) AS ActivityName,
           -- сектор = частина коду до першої дужки: '7(a)(i)' -> '7'
           CASE WHEN CHARINDEX('(', mainActivityCode) > 1
                THEN LEFT(mainActivityCode, CHARINDEX('(', mainActivityCode) - 1)
                ELSE mainActivityCode
           END AS SectorKey
    FROM #Facility
    WHERE mainActivityCode IS NOT NULL
    GROUP BY mainActivityCode
) a
LEFT JOIN #Sector s ON s.SectorCode = a.SectorKey;

-- 4.5 Dim_EconomicActivity: NACE Rev.2, один рядок на код
SET IDENTITY_INSERT dbo.Dim_EconomicActivity ON;
INSERT INTO dbo.Dim_EconomicActivity (EconomicActivity_SK, ClassificationScheme, EconomicActivityCode, EconomicActivityName)
VALUES (-1, N'NACE Rev.2', N'N/A', N'Not reported');
SET IDENTITY_INSERT dbo.Dim_EconomicActivity OFF;
EXEC #ResetIdentity 'dbo.Dim_EconomicActivity';

INSERT INTO dbo.Dim_EconomicActivity (ClassificationScheme, EconomicActivityCode, EconomicActivityName)
SELECT N'NACE Rev.2', NACEMainEconomicActivityCode, MAX(NACEMainEconomicActivityName)
FROM #FacilityNace
WHERE NACEMainEconomicActivityCode IS NOT NULL
GROUP BY NACEMainEconomicActivityCode;

-- 4.6 Dim_Site: один рядок на Site_INSPIRE_ID
SET IDENTITY_INSERT dbo.Dim_Site ON;
INSERT INTO dbo.Dim_Site (Site_SK, Site_INSPIRE_ID, SiteName, CountryCode, Coordinates_Lat, Coordinates_Lon)
VALUES (-1, N'UNKNOWN', N'Unknown site', NULL, NULL, NULL);
SET IDENTITY_INSERT dbo.Dim_Site OFF;
EXEC #ResetIdentity 'dbo.Dim_Site';

INSERT INTO dbo.Dim_Site (Site_INSPIRE_ID, SiteName, CountryCode, Coordinates_Lat, Coordinates_Lon)
SELECT Site_INSPIRE_ID, nameOfFeature, countryCode, pointGeometryLat, pointGeometryLon
FROM (
    SELECT s.*,
           ROW_NUMBER() OVER (PARTITION BY s.Site_INSPIRE_ID ORDER BY s.fileId_EUReg DESC) AS rn
    FROM EEA_Industrial.dbo.[1_ProductionSite] s
    WHERE s.Site_INSPIRE_ID IS NOT NULL
) x
WHERE rn = 1;

-- 4.7 Dim_Facility: один рядок на Facility_INSPIRE_ID
INSERT INTO dbo.Dim_Facility
    (Site_SK, Activity_SK, EconomicActivity_SK, Facility_INSPIRE_ID, FacilityName, ParentCompanyName, City, StreetName)
SELECT ISNULL(s.Site_SK, -1),
       ISNULL(da.Activity_SK, -1),
       ISNULL(de.EconomicActivity_SK, -1),
       f.Facility_INSPIRE_ID,
       f.nameOfFeature,
       f.parentCompanyName,
       f.city,
       f.streetName
FROM #Facility f
LEFT JOIN dbo.Dim_Site s ON s.Site_INSPIRE_ID = f.Parent_Site_INSPIRE_ID
LEFT JOIN dbo.Dim_Activity da
       ON da.ClassificationScheme = N'E-PRTR Annex I'
      AND da.ActivityCode = f.mainActivityCode
LEFT JOIN #FacilityNace n ON n.Facility_INSPIRE_ID = f.Facility_INSPIRE_ID
LEFT JOIN dbo.Dim_EconomicActivity de
       ON de.ClassificationScheme = N'NACE Rev.2'
      AND de.EconomicActivityCode = n.NACEMainEconomicActivityCode;
GO

/* ============================ 5. ФАКТ ============================ */
PRINT '5. Populating Facts...';

-- 5.1 Викиди в air / water / land
INSERT INTO dbo.Fact_Pollutant_Releases
    (Facility_SK, Date_SK, Pollutant_SK, Medium_SK, Method_SK, Quantity_KG, AccidentalQuantity_KG)
SELECT f.Facility_SK,
       r.reportingYear * 10000 + 101,
       p.Pollutant_SK,
       m.Medium_SK,
       ISNULL(dm.Method_SK, -1),
       SUM(r.totalPollutantQuantityKg),
       SUM(r.accidentalPollutantQuantityKG)
FROM #Rel r
JOIN dbo.Dim_Facility  f ON f.Facility_INSPIRE_ID = r.Facility_INSPIRE_ID
JOIN dbo.Dim_Pollutant p ON p.PollutantCode = r.pollutantCode
JOIN dbo.Dim_Medium    m ON m.MediumName = r.medium AND m.FlowType = N'Release'
LEFT JOIN dbo.Dim_Method dm ON dm.MethodTypeCode = r.MethodTypeCode AND dm.MethodCode = r.MethodCode
GROUP BY f.Facility_SK, r.reportingYear, p.Pollutant_SK, m.Medium_SK, ISNULL(dm.Method_SK, -1);

-- 5.2 Передачі зі стічними водами (Transfer)
DECLARE @Wastewater_SK INT = (SELECT Medium_SK FROM dbo.Dim_Medium WHERE MediumName = N'Wastewater');

INSERT INTO dbo.Fact_Pollutant_Releases
    (Facility_SK, Date_SK, Pollutant_SK, Medium_SK, Method_SK, Quantity_KG, AccidentalQuantity_KG)
SELECT f.Facility_SK,
       t.reportingYear * 10000 + 101,
       p.Pollutant_SK,
       @Wastewater_SK,
       ISNULL(dm.Method_SK, -1),
       SUM(t.totalPollutantQuantityKg),
       NULL                                    -- аварійність для передач не звітується
FROM #Trf t
JOIN dbo.Dim_Facility  f ON f.Facility_INSPIRE_ID = t.Facility_INSPIRE_ID
JOIN dbo.Dim_Pollutant p ON p.PollutantCode = t.pollutantCode
LEFT JOIN dbo.Dim_Method dm ON dm.MethodTypeCode = t.MethodTypeCode AND dm.MethodCode = t.MethodCode
GROUP BY f.Facility_SK, t.reportingYear, p.Pollutant_SK, ISNULL(dm.Method_SK, -1);
GO

/* ========================= 6. ПЕРЕВІРКИ ========================= */
PRINT '6. Validation...';

-- 6.1 Звірка сум: Source_KG має дорівнювати DW_KG
SELECT N'Release (air/water/land)' AS Flow,
       (SELECT SUM(totalPollutantQuantityKg) FROM #Rel) AS Source_KG,
       (SELECT SUM(fp.Quantity_KG)
          FROM dbo.Fact_Pollutant_Releases fp
          JOIN dbo.Dim_Medium m ON m.Medium_SK = fp.Medium_SK
         WHERE m.FlowType = N'Release') AS DW_KG
UNION ALL
SELECT N'Transfer (wastewater)',
       (SELECT SUM(totalPollutantQuantityKg) FROM #Trf),
       (SELECT SUM(fp.Quantity_KG)
          FROM dbo.Fact_Pollutant_Releases fp
          JOIN dbo.Dim_Medium m ON m.Medium_SK = fp.Medium_SK
         WHERE m.FlowType = N'Transfer');

-- 6.2 Що відсіялося і чому (має бути порожньо)
SELECT N'Unknown medium' AS Reason, r.medium AS Detail,
       COUNT(*) AS Rows_Lost, SUM(r.totalPollutantQuantityKg) AS Lost_KG
FROM #Rel r
WHERE NOT EXISTS (SELECT 1 FROM dbo.Dim_Medium m WHERE m.MediumName = r.medium AND m.FlowType = N'Release')
GROUP BY r.medium
UNION ALL
SELECT N'Facility not in 2_ProductionFacility', x.Flow,
       COUNT(*), SUM(x.totalPollutantQuantityKg)
FROM (
    SELECT N'Release' AS Flow, Facility_INSPIRE_ID, totalPollutantQuantityKg FROM #Rel
    UNION ALL
    SELECT N'Transfer', Facility_INSPIRE_ID, totalPollutantQuantityKg FROM #Trf
) x
WHERE NOT EXISTS (SELECT 1 FROM dbo.Dim_Facility f WHERE f.Facility_INSPIRE_ID = x.Facility_INSPIRE_ID)
GROUP BY x.Flow;

-- 6.3 Розміри вимірів і перевірка ключів (Min_Generated_SK має бути 1)
SELECT N'Dim_Site' AS TableName, COUNT(*) AS Rows_Total, MIN(CASE WHEN Site_SK > -1 THEN Site_SK END) AS Min_Generated_SK FROM dbo.Dim_Site
UNION ALL SELECT N'Dim_Activity',         COUNT(*), MIN(CASE WHEN Activity_SK > -1 THEN Activity_SK END)                 FROM dbo.Dim_Activity
UNION ALL SELECT N'Dim_EconomicActivity', COUNT(*), MIN(CASE WHEN EconomicActivity_SK > -1 THEN EconomicActivity_SK END) FROM dbo.Dim_EconomicActivity
UNION ALL SELECT N'Dim_Method',           COUNT(*), MIN(CASE WHEN Method_SK > -1 THEN Method_SK END)                     FROM dbo.Dim_Method
UNION ALL SELECT N'Dim_Pollutant',        COUNT(*), MIN(Pollutant_SK)                                                    FROM dbo.Dim_Pollutant
UNION ALL SELECT N'Dim_Medium',           COUNT(*), MIN(Medium_SK)                                                       FROM dbo.Dim_Medium
UNION ALL SELECT N'Dim_Facility',         COUNT(*), MIN(Facility_SK)                                                     FROM dbo.Dim_Facility
UNION ALL SELECT N'Fact',                 COUNT(*), NULL                                                                 FROM dbo.Fact_Pollutant_Releases;

-- 6.4 "Unknown"-члени в об'єктах і факті
SELECT
    (SELECT COUNT(*) FROM dbo.Dim_Facility WHERE Site_SK = -1)             AS Facilities_Unknown_Site,
    (SELECT COUNT(*) FROM dbo.Dim_Facility WHERE Activity_SK = -1)         AS Facilities_Unknown_Activity,
    (SELECT COUNT(*) FROM dbo.Dim_Facility WHERE EconomicActivity_SK = -1) AS Facilities_Unknown_NACE,
    (SELECT COUNT(*) FROM dbo.Fact_Pollutant_Releases WHERE Method_SK = -1) AS Fact_Unknown_Method;

-- 6.5 Розподіл діяльностей за секторами (Unknown sector має бути лише -1)
SELECT SectorCode, SectorName, COUNT(*) AS Activities
FROM dbo.Dim_Activity
GROUP BY SectorCode, SectorName
ORDER BY SectorCode;

PRINT 'ETL PROCESS COMPLETED SUCCESSFULLY';
