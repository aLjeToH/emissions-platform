/* =====================================================================
   002: es.usp_RunInference — year-scoped clean-up, transaction, run lock

   Agreed with the author on 2026-12-06 (decision 1, option a).
   Original version: docs/thesis-sql/ES_03_InferenceEngine.original.sql
   (run that file to roll back).

   What changed compared with the original (inference logic is unchanged):
   1. Clean-up of working memory:
        - no parameters  -> TRUNCATE all four tables (as before);
        - with years     -> DELETE only the cases of [@YearFrom; @YearTo]
                            and their facts, firings and results.
   2. Steps 2–6 work only with the cases of the current run (#run_case),
      because other years now stay in es.Assessment_Case.
   3. Run statistics in es.Inference_Run are counted for this run only.
   4. Everything after the es.Inference_Run insert runs in one transaction
      with TRY/CATCH and XACT_ABORT: on error all changes are rolled back,
      the previous results stay, FinishedAt stays NULL, and the error is
      re-thrown to the caller (the API stores the message).
   5. sp_getapplock: only one run at a time (also protects against a manual
      run from SSMS while the API runs one). A second run fails at once.
   6. Parameter check: @YearFrom must not be greater than @YearTo.
   ===================================================================== */

USE EEA_Industrial_DW_1f;
GO

CREATE OR ALTER PROCEDURE es.usp_RunInference
    @YearFrom INT = NULL,
    @YearTo   INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;   -- [new] any runtime error dooms the transaction

    -- [new] parameter check
    IF @YearFrom IS NOT NULL AND @YearTo IS NOT NULL AND @YearFrom > @YearTo
        THROW 50001, N'@YearFrom must not be greater than @YearTo.', 1;

    -- [new] only one inference run at a time. Taken before the journal insert,
    -- so a rejected second run leaves no row in es.Inference_Run.
    -- Session lock: released below, or automatically when the connection closes.
    DECLARE @lock INT;
    EXEC @lock = sp_getapplock @Resource = N'es.usp_RunInference',
                               @LockMode = N'Exclusive',
                               @LockOwner = N'Session',
                               @LockTimeout = 0;
    IF @lock < 0
        THROW 50002, N'Another inference run is already in progress.', 1;

    DECLARE @Run_ID INT;

    BEGIN TRY
        -- journal row is written outside the transaction, so a failed run stays visible
        INSERT INTO es.Inference_Run (StartedAt, YearFrom, YearTo, ActiveRules)
        VALUES (SYSDATETIME(), @YearFrom, @YearTo, (SELECT COUNT(*) FROM es.[Rule] WHERE IsActive = 1));
        SET @Run_ID = SCOPE_IDENTITY();

        BEGIN TRANSACTION;

        -- Очищення робочої пам'яті
        IF @YearFrom IS NULL AND @YearTo IS NULL
        BEGIN
            -- full run: as in the original
            TRUNCATE TABLE es.Assessment_Result;
            TRUNCATE TABLE es.Rule_Firing;
            TRUNCATE TABLE es.Case_Fact;
            TRUNCATE TABLE es.Assessment_Case;
        END
        ELSE
        BEGIN
            -- [new] partial run: delete only the requested years
            IF OBJECT_ID('tempdb..#old_case') IS NOT NULL DROP TABLE #old_case;
            SELECT Case_ID
            INTO #old_case
            FROM es.Assessment_Case
            WHERE (@YearFrom IS NULL OR [Year] >= @YearFrom)
              AND (@YearTo   IS NULL OR [Year] <= @YearTo);
            ALTER TABLE #old_case ADD PRIMARY KEY (Case_ID);

            DELETE t FROM es.Assessment_Result t JOIN #old_case o ON o.Case_ID = t.Case_ID;
            DELETE t FROM es.Rule_Firing       t JOIN #old_case o ON o.Case_ID = t.Case_ID;
            DELETE t FROM es.Case_Fact         t JOIN #old_case o ON o.Case_ID = t.Case_ID;
            DELETE t FROM es.Assessment_Case   t JOIN #old_case o ON o.Case_ID = t.Case_ID;
        END;

        /* ---------- 1. Об'єкти оцінювання і KPI ---------- */

        -- Річні викиди в довкілля: підприємство × забруднювач × рік
        IF OBJECT_ID('tempdb..#rel') IS NOT NULL DROP TABLE #rel;

        SELECT fp.Facility_SK, fp.Pollutant_SK, d.[Year],
               SUM(fp.Quantity_KG)           AS Release_KG,
               SUM(fp.AccidentalQuantity_KG) AS Accidental_KG
        INTO #rel
        FROM dbo.Fact_Pollutant_Releases fp
        JOIN dbo.Dim_Medium m ON m.Medium_SK = fp.Medium_SK AND m.FlowType = N'Release'
        JOIN dbo.Dim_Date   d ON d.Date_SK   = fp.Date_SK
        GROUP BY fp.Facility_SK, fp.Pollutant_SK, d.[Year];

        CREATE CLUSTERED INDEX IX_rel ON #rel (Facility_SK, Pollutant_SK, [Year]);

        -- Переважний метод визначення викиду (за найбільшою часткою кількості)
        IF OBJECT_ID('tempdb..#method') IS NOT NULL DROP TABLE #method;

        WITH m AS (
            SELECT fp.Facility_SK, fp.Pollutant_SK, d.[Year], mt.MethodTypeCode, SUM(fp.Quantity_KG) AS Q
            FROM dbo.Fact_Pollutant_Releases fp
            JOIN dbo.Dim_Medium md ON md.Medium_SK = fp.Medium_SK AND md.FlowType = N'Release'
            JOIN dbo.Dim_Date   d  ON d.Date_SK    = fp.Date_SK
            JOIN dbo.Dim_Method mt ON mt.Method_SK = fp.Method_SK
            GROUP BY fp.Facility_SK, fp.Pollutant_SK, d.[Year], mt.MethodTypeCode
        ),
        mr AS (
            SELECT *, ROW_NUMBER() OVER (PARTITION BY Facility_SK, Pollutant_SK, [Year]
                                         ORDER BY Q DESC, MethodTypeCode) AS rn
            FROM m
        )
        SELECT Facility_SK, Pollutant_SK, [Year], MethodTypeCode
        INTO #method
        FROM mr
        WHERE rn = 1;

        CREATE CLUSTERED INDEX IX_method ON #method (Facility_SK, Pollutant_SK, [Year]);

        WITH base AS (
            SELECT r.Facility_SK, r.Pollutant_SK, r.[Year], r.Release_KG, r.Accidental_KG,
                   s.CountryCode, f.Activity_SK, a.ActivityCode, a.SectorCode, p.PollutantCode,
                   b.Baseline3Y_KG,
                   -- знаменник внеску: усі підприємства того ж виду діяльності в країні
                   SUM(r.Release_KG) OVER (PARTITION BY s.CountryCode, f.Activity_SK, r.Pollutant_SK, r.[Year]) AS Group_KG,
                   COUNT(*)          OVER (PARTITION BY s.CountryCode, f.Activity_SK, r.Pollutant_SK, r.[Year]) AS GroupFacilities,
                   -- ознаки для правил Data Mining (визначення збігаються з DM_01_PrepareData.sql)
                   NTILE(5) OVER (PARTITION BY r.Pollutant_SK, r.[Year] ORDER BY r.Release_KG)          AS SizeQuintile,
                   COUNT(*) OVER (PARTITION BY r.Facility_SK, r.Pollutant_SK ORDER BY r.[Year]
                                  ROWS UNBOUNDED PRECEDING)                                             AS HistoryYears,
                   ISNULL(mt.MethodTypeCode, N'UNK')                                                    AS MethodType,
                   fcl.ClusterCode
            FROM #rel r
            LEFT JOIN #method mt ON mt.Facility_SK = r.Facility_SK AND mt.Pollutant_SK = r.Pollutant_SK AND mt.[Year] = r.[Year]
            LEFT JOIN dm.FacilityCluster fcl ON fcl.Facility_SK = r.Facility_SK
            JOIN dbo.Dim_Facility  f ON f.Facility_SK  = r.Facility_SK
            JOIN dbo.Dim_Site      s ON s.Site_SK      = f.Site_SK
            JOIN dbo.Dim_Activity  a ON a.Activity_SK  = f.Activity_SK
            JOIN dbo.Dim_Pollutant p ON p.Pollutant_SK = r.Pollutant_SK
            OUTER APPLY (
                -- базовий рівень: середнє за наявні роки з трьох попередніх (як Avg(LastPeriods(3,…)) у кубі)
                SELECT AVG(h.Release_KG) AS Baseline3Y_KG
                FROM #rel h
                WHERE h.Facility_SK  = r.Facility_SK
                  AND h.Pollutant_SK = r.Pollutant_SK
                  AND h.[Year] BETWEEN r.[Year] - 3 AND r.[Year] - 1
            ) b
        )
        INSERT INTO es.Assessment_Case
            (Run_ID, Facility_SK, Pollutant_SK, [Year], CountryCode, Activity_SK, ActivityCode, SectorCode, PollutantCode,
             Release_KG, Accidental_KG, Baseline3Y_KG, TrendIndex, AccidentalShare, ContributionShare, GroupFacilities,
             SizeClass, MethodType, HistoryBand, GroupBand, ClusterCode)
        SELECT @Run_ID, Facility_SK, Pollutant_SK, [Year], CountryCode, Activity_SK, ActivityCode, SectorCode, PollutantCode,
               Release_KG, Accidental_KG, Baseline3Y_KG,
               CASE WHEN Baseline3Y_KG > 0 THEN Release_KG / Baseline3Y_KG END,
               CASE WHEN Release_KG    > 0 THEN ISNULL(Accidental_KG, 0) / Release_KG * 100 END,
               CASE WHEN Group_KG      > 0 THEN Release_KG / Group_KG * 100 END,
               GroupFacilities,
               CHOOSE(SizeQuintile, N'XS', N'S', N'M', N'L', N'XL'),
               MethodType,
               CASE WHEN HistoryYears <= 2 THEN N'H1_2' WHEN HistoryYears <= 5 THEN N'H3_5' ELSE N'H6P' END,
               CASE WHEN GroupFacilities = 1 THEN N'G1' WHEN GroupFacilities <= 5 THEN N'G2_5'
                    WHEN GroupFacilities <= 20 THEN N'G6_20' ELSE N'G21P' END,
               ClusterCode
        FROM base
        WHERE (@YearFrom IS NULL OR [Year] >= @YearFrom)
          AND (@YearTo   IS NULL OR [Year] <= @YearTo);

        -- [new] cases of this run only; steps 2–6 work with them
        IF OBJECT_ID('tempdb..#run_case') IS NOT NULL DROP TABLE #run_case;
        SELECT Case_ID INTO #run_case FROM es.Assessment_Case WHERE Run_ID = @Run_ID;
        ALTER TABLE #run_case ADD PRIMARY KEY (Case_ID);

        /* ---------- 2. Факти: числові KPI та атрибути ---------- */
        INSERT INTO es.Case_Fact (Case_ID, FactCode, FactValue, NumValue)
        SELECT c.Case_ID, v.FactCode, v.FactValue, v.NumValue
        FROM es.Assessment_Case c
        JOIN #run_case rc ON rc.Case_ID = c.Case_ID                                   -- [new]
        CROSS APPLY (VALUES
            (N'TREND_INDEX',    CONVERT(NVARCHAR(60), CAST(c.TrendIndex        AS DECIMAL(38,6))), c.TrendIndex),
            (N'ACCIDENT_SHARE', CONVERT(NVARCHAR(60), CAST(c.AccidentalShare   AS DECIMAL(38,6))), c.AccidentalShare),
            (N'CONTRIB_SHARE',  CONVERT(NVARCHAR(60), CAST(c.ContributionShare AS DECIMAL(38,6))), c.ContributionShare),
            (N'GROUP_SIZE',     CONVERT(NVARCHAR(60), c.GroupFacilities), CAST(c.GroupFacilities AS FLOAT)),
            (N'SECTOR',         c.SectorCode,    CAST(NULL AS FLOAT)),
            (N'ACTIVITY',       c.ActivityCode,  CAST(NULL AS FLOAT)),
            (N'COUNTRY',        c.CountryCode,   CAST(NULL AS FLOAT)),
            (N'POLLUTANT',      c.PollutantCode, CAST(NULL AS FLOAT)),
            (N'SIZE_CLASS',     c.SizeClass,     CAST(NULL AS FLOAT)),
            (N'METHOD_TYPE',    c.MethodType,    CAST(NULL AS FLOAT)),
            (N'HISTORY_BAND',   c.HistoryBand,   CAST(NULL AS FLOAT)),
            (N'GROUP_BAND',     c.GroupBand,     CAST(NULL AS FLOAT)),
            (N'CLUSTER',        c.ClusterCode,   CAST(NULL AS FLOAT))
        ) AS v (FactCode, FactValue, NumValue)
        WHERE v.FactValue IS NOT NULL;

        /* ---------- 3. Фазифікація: числа -> рівні ---------- */
        INSERT INTO es.Case_Fact (Case_ID, FactCode, FactValue, NumValue)
        SELECT f.Case_ID, l.FactCode, l.LevelCode, NULL
        FROM es.Case_Fact f
        JOIN #run_case rc ON rc.Case_ID = f.Case_ID                                   -- [new]
        JOIN es.KPI_Level l
          ON l.SourceFactCode = f.FactCode
         AND (l.MinExclusive IS NULL OR f.NumValue >  l.MinExclusive)
         AND (l.MaxInclusive IS NULL OR f.NumValue <= l.MaxInclusive)
        WHERE f.NumValue IS NOT NULL;

        -- 3a. Динаміка невідома (немає даних за попередні роки): явний рівень UNKNOWN,
        --     як у навчальній вибірці дерева рішень, щоб для таких випадків спрацьовували правила прогнозу
        INSERT INTO es.Case_Fact (Case_ID, FactCode, FactValue, NumValue)
        SELECT c.Case_ID, N'TREND_LEVEL', N'UNKNOWN', NULL
        FROM es.Assessment_Case c
        JOIN #run_case rc ON rc.Case_ID = c.Case_ID                                   -- [new]
        WHERE c.TrendIndex IS NULL;

        -- 3b. Область застосування прогнозу: NORMAL — індекс у межах [0.3333; 3] або невідомий,
        --     ANOMALY — аномальна зміна (підозра на помилку звітності, правила A01/A02)
        INSERT INTO es.Case_Fact (Case_ID, FactCode, FactValue, NumValue)
        SELECT c.Case_ID, N'TREND_RANGE',
               CASE WHEN c.TrendIndex IS NULL OR c.TrendIndex BETWEEN 0.3333 AND 3
                    THEN N'NORMAL' ELSE N'ANOMALY' END,
               NULL
        FROM es.Assessment_Case c
        JOIN #run_case rc ON rc.Case_ID = c.Case_ID;                                  -- [new]

        /* ---------- 4. Зіставлення з правилами ---------- */
        IF OBJECT_ID('tempdb..#rule_size') IS NOT NULL DROP TABLE #rule_size;
        SELECT rc.Rule_ID, COUNT(*) AS ConditionCount
        INTO #rule_size
        FROM es.Rule_Condition rc
        JOIN es.[Rule] r ON r.Rule_ID = rc.Rule_ID AND r.IsActive = 1
        GROUP BY rc.Rule_ID;

        WITH cond_match AS (
            SELECT f.Case_ID, rc.Rule_ID, rc.ConditionNo
            FROM es.Rule_Condition rc
            JOIN #rule_size rs ON rs.Rule_ID = rc.Rule_ID
            JOIN es.Case_Fact f ON f.FactCode = rc.FactCode
            JOIN #run_case run ON run.Case_ID = f.Case_ID                             -- [new]
            WHERE (rc.Operator = N'='  AND f.FactValue =  rc.Value)
               OR (rc.Operator = N'<>' AND f.FactValue <> rc.Value)
               OR (rc.Operator = N'IN' AND EXISTS (SELECT 1 FROM STRING_SPLIT(rc.Value, N',') s
                                                   WHERE LTRIM(RTRIM(s.value)) = f.FactValue))
               OR (rc.Operator = N'>'  AND f.NumValue >  TRY_CAST(rc.Value AS FLOAT))
               OR (rc.Operator = N'>=' AND f.NumValue >= TRY_CAST(rc.Value AS FLOAT))
               OR (rc.Operator = N'<'  AND f.NumValue <  TRY_CAST(rc.Value AS FLOAT))
               OR (rc.Operator = N'<=' AND f.NumValue <= TRY_CAST(rc.Value AS FLOAT))
        )
        INSERT INTO es.Rule_Firing (Case_ID, Rule_ID, IsSelected)
        SELECT m.Case_ID, m.Rule_ID, 0
        FROM cond_match m
        JOIN #rule_size rs ON rs.Rule_ID = m.Rule_ID
        GROUP BY m.Case_ID, m.Rule_ID, rs.ConditionCount
        HAVING COUNT(DISTINCT m.ConditionNo) = rs.ConditionCount;

        /* ---------- 5. Розв'язання конфліктів ---------- */
        WITH ranked AS (
            SELECT rf.Case_ID, rf.Rule_ID,
                   ROW_NUMBER() OVER (PARTITION BY rf.Case_ID
                                      ORDER BY rs.ConditionCount DESC, r.PriorityRank DESC, r.Confidence DESC, r.Rule_ID) AS rn
            FROM es.Rule_Firing rf
            JOIN #run_case run ON run.Case_ID = rf.Case_ID                            -- [new]
            JOIN es.[Rule] r   ON r.Rule_ID  = rf.Rule_ID AND r.RuleType = N'BASE'
            JOIN #rule_size rs ON rs.Rule_ID = rf.Rule_ID
        )
        UPDATE rf SET IsSelected = 1
        FROM es.Rule_Firing rf
        JOIN ranked k ON k.Case_ID = rf.Case_ID AND k.Rule_ID = rf.Rule_ID
        WHERE k.rn = 1;

        UPDATE rf SET IsSelected = 1
        FROM es.Rule_Firing rf
        JOIN #run_case run ON run.Case_ID = rf.Case_ID                                -- [new]
        JOIN es.[Rule] r ON r.Rule_ID = rf.Rule_ID AND r.RuleType = N'MODIFIER';

        /* ---------- 6. Висновок ---------- */
        WITH sel AS (
            SELECT rf.Case_ID, r.Rule_ID, r.RuleCode, r.RuleType, r.Category, r.PriorityRank, r.PriorityShift,
                   r.ForecastClass, r.Confidence, r.Recommendation_UA,
                   REPLACE(REPLACE(REPLACE(r.Explanation_UA,
                       N'{TREND}',    ISNULL(CONVERT(NVARCHAR(40), CAST(ROUND(c.TrendIndex, 2)        AS DECIMAL(38,2))), N'н/д')),
                       N'{CONTRIB}',  ISNULL(CONVERT(NVARCHAR(40), CAST(ROUND(c.ContributionShare, 1) AS DECIMAL(38,1))), N'н/д')),
                       N'{ACCIDENT}', ISNULL(CONVERT(NVARCHAR(40), CAST(ROUND(c.AccidentalShare, 2)   AS DECIMAL(38,2))), N'н/д'))
                   AS Explanation
            FROM es.Rule_Firing rf
            JOIN #run_case run        ON run.Case_ID = rf.Case_ID                     -- [new]
            JOIN es.[Rule] r          ON r.Rule_ID = rf.Rule_ID
            JOIN es.Assessment_Case c ON c.Case_ID = rf.Case_ID
            WHERE rf.IsSelected = 1
        ),
        agg AS (
            SELECT Case_ID,
                   MAX(CASE WHEN RuleType = N'BASE' THEN Rule_ID END)      AS BaseRule_ID,
                   MAX(CASE WHEN RuleType = N'BASE' THEN PriorityRank END) AS BaseRank,
                   SUM(CASE WHEN RuleType = N'MODIFIER' THEN PriorityShift ELSE 0 END) AS Shift,
                   MAX(CASE WHEN Category = N'DATA_QUALITY' THEN 1 ELSE 0 END)         AS DataCheck,
                   MAX(CASE WHEN Category = N'FORECAST' THEN ForecastClass END)        AS ForecastClass,
                   MAX(CASE WHEN Category = N'FORECAST' THEN CAST(Confidence AS FLOAT) END) AS ForecastProb,
                   STRING_AGG(CAST(RuleCode AS NVARCHAR(MAX)), N', ')
                       WITHIN GROUP (ORDER BY RuleType, RuleCode) AS RulesFired,
                   STRING_AGG(CAST(Recommendation_UA AS NVARCHAR(MAX)), N' ')
                       WITHIN GROUP (ORDER BY RuleType, RuleCode) AS Recommendation,
                   STRING_AGG(CAST(RuleCode + N': ' + Explanation AS NVARCHAR(MAX)), N'; ')
                       WITHIN GROUP (ORDER BY RuleType, RuleCode) AS Explanation
            FROM sel
            GROUP BY Case_ID
        )
        INSERT INTO es.Assessment_Result
            (Case_ID, BaseRule_ID, BasePriorityRank, PriorityShift, FinalPriorityRank, DataCheckRequired,
             ForecastClass, ForecastProbability, RulesFired, Recommendation_UA, Explanation_UA)
        SELECT c.Case_ID,
               a.BaseRule_ID,
               ISNULL(a.BaseRank, 0),
               ISNULL(a.Shift, 0),
               CASE WHEN a.BaseRank IS NULL THEN 0
                    WHEN a.BaseRank + ISNULL(a.Shift, 0) > 4 THEN 4
                    ELSE a.BaseRank + ISNULL(a.Shift, 0) END,
               ISNULL(a.DataCheck, 0),
               a.ForecastClass,
               a.ForecastProb,
               a.RulesFired,
               ISNULL(a.Recommendation, N'Недостатньо даних для оцінки.'),
               ISNULL(a.Explanation,    N'Жодне правило не спрацювало: значення KPI не визначено.')
        FROM es.Assessment_Case c
        JOIN #run_case run ON run.Case_ID = c.Case_ID                                 -- [new]
        LEFT JOIN agg a ON a.Case_ID = c.Case_ID;

        /* ---------- Журнал ---------- */
        -- [new] counts for this run only (other years may stay in the tables)
        UPDATE es.Inference_Run
        SET FinishedAt   = SYSDATETIME(),
            CasesCount   = (SELECT COUNT(*) FROM #run_case),
            FactsCount   = (SELECT COUNT(*) FROM es.Case_Fact   t JOIN #run_case run ON run.Case_ID = t.Case_ID),
            FiringsCount = (SELECT COUNT(*) FROM es.Rule_Firing t JOIN #run_case run ON run.Case_ID = t.Case_ID)
        WHERE Run_ID = @Run_ID;

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        -- [new] roll back everything: previous results stay as they were;
        -- es.Inference_Run keeps the row with FinishedAt = NULL (failed run)
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        EXEC sp_releaseapplock @Resource = N'es.usp_RunInference', @LockOwner = N'Session';
        THROW;
    END CATCH;

    EXEC sp_releaseapplock @Resource = N'es.usp_RunInference', @LockOwner = N'Session';

    SELECT * FROM es.Inference_Run WHERE Run_ID = @Run_ID;
END;
GO
