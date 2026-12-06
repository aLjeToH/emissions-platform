/* =====================================================================
   Data Mining — 3. ПЕРЕНЕСЕННЯ ПРАВИЛ ДЕРЕВА РІШЕНЬ У БАЗУ ЗНАНЬ ЕС

   Джерело: dm.TreeRule, dm.TreeRuleCondition (DM_02_DecisionTree.py)
   Приймач: es.[Rule], es.Rule_Condition  (KnowledgeSource = DATA_MINING, Category = FORECAST)

   Переносяться ВСІ листи дерева. Кожне правило отримує рівень упевненості
   за імовірністю найчастішого класу в листі (однакові пороги для всіх класів):
       висока   — імовірність >= 0.70  → прогноз + рекомендація
       середня  — 0.55 .. 0.70         → прогноз + рекомендація
       низька   — < 0.55               → «Невизначено» (ForecastClass = UNCERTAIN), без рекомендації
   Обґрунтування рівнів — таблиця калібрування наприкінці скрипту
   (точність кожного рівня на тестовій вибірці).

   Правила FORECAST не змінюють рівень пріоритету (PriorityShift = 0).
   Область застосування = область навчання: ключові забруднювачі,
   без аномальних значень індексу динаміки (факт TREND_RANGE = NORMAL;
   випадки з невідомою динамікою входять в область, як і в навчальній вибірці).

   Скрипт можна запускати повторно.
   ===================================================================== */

USE EEA_Industrial_DW_1f;
GO
SET NOCOUNT ON;

DECLARE @High   FLOAT = 0.70;
DECLARE @Medium FLOAT = 0.55;

DECLARE @KeyPollutants NVARCHAR(400) =
    (SELECT STRING_AGG(PollutantCode, N',') FROM dm.KeyPollutant);

/* ---------- 1. Видалити попередні правила дерева ---------- */
DELETE FROM es.[Rule] WHERE KnowledgeSource = N'DATA_MINING' AND Category = N'FORECAST';

/* ---------- 2. Усі листи з рівнем упевненості ---------- */
IF OBJECT_ID('tempdb..#sel') IS NOT NULL DROP TABLE #sel;

SELECT t.*,
       N'DT' + RIGHT(N'000' + CAST(t.LeafID AS NVARCHAR(10)), 3) AS RuleCode,
       CASE WHEN t.Probability >= @High   THEN N'HIGH'
            WHEN t.Probability >= @Medium THEN N'MEDIUM'
            ELSE N'LOW' END AS ConfLevel,
       CASE t.PredictedClass WHEN N'INCREASE' THEN N'зростання'
                             WHEN N'DECREASE' THEN N'зниження'
                             ELSE N'стабільність' END AS ClassUA
INTO #sel
FROM dm.TreeRule t;

/* ---------- 3. Правила ---------- */
INSERT INTO es.[Rule] (RuleCode, RuleType, Category, Description_UA, PriorityRank, PriorityShift, ForecastClass,
                       Recommendation_UA, Explanation_UA, KnowledgeSource, SourceReference, Confidence, Support)
SELECT s.RuleCode,
       N'MODIFIER',
       N'FORECAST',
       N'Дерево рішень, лист ' + CAST(s.LeafID AS NVARCHAR(10)) + N': '
           + CASE s.ConfLevel WHEN N'LOW' THEN N'прогноз невизначений'
                              ELSE N'прогноз «' + s.ClassUA + N'»' END
           + N' (упевненість: ' + CASE s.ConfLevel WHEN N'HIGH' THEN N'висока'
                                                   WHEN N'MEDIUM' THEN N'середня' ELSE N'низька' END + N')',
       NULL,
       0,
       CASE WHEN s.ConfLevel = N'LOW' THEN N'UNCERTAIN' ELSE s.PredictedClass END,
       CASE
           WHEN s.ConfLevel = N'LOW'               THEN N''
           WHEN s.PredictedClass = N'INCREASE'     THEN N'Прогноз: зростання викидів наступного року — вжити превентивних заходів і посилити моніторинг.'
           WHEN s.PredictedClass = N'DECREASE'     THEN N'Прогноз: зниження викидів наступного року.'
           ELSE                                         N'Прогноз: суттєвих змін викидів наступного року не очікується.'
       END,
       CASE
           WHEN s.ConfLevel = N'LOW' THEN
               N'прогноз невизначений: найімовірніше — ' + s.ClassUA
               + N', але лише з імовірністю '
               + CONVERT(NVARCHAR(10), CAST(ROUND(s.Probability * 100, 0) AS INT)) + N'%'
           ELSE
               N'прогноз: викиди наступного року '
               + CASE s.PredictedClass WHEN N'INCREASE' THEN N'зростуть'
                                       WHEN N'DECREASE' THEN N'знизяться'
                                       ELSE N'залишаться стабільними' END
               + N' (імовірність ' + CONVERT(NVARCHAR(10), CAST(ROUND(s.Probability * 100, 0) AS INT)) + N'%'
               + N', упевненість ' + CASE s.ConfLevel WHEN N'HIGH' THEN N'висока' ELSE N'середня' END
               + N'; схожих випадків у минулому: ' + FORMAT(s.Support, N'#,0', 'uk-UA') + N')'
       END,
       N'DATA_MINING',
       N'DecisionTreeClassifier (scikit-learn): entropy, max_depth=6, min_samples_leaf=1000; точність листа на тесті '
           + CONVERT(NVARCHAR(10), CAST(s.TestAccuracy AS DECIMAL(4,2)))
           + N' (n = ' + CAST(s.TestSupport AS NVARCHAR(10)) + N')',
       CAST(s.Probability AS DECIMAL(5,4)),
       s.Support
FROM #sel s;

/* ---------- 4. Умови: шлях дерева + область застосування ---------- */
INSERT INTO es.Rule_Condition (Rule_ID, ConditionNo, FactCode, Operator, Value)
SELECT r.Rule_ID, c.ConditionNo, c.FactCode, c.Operator, c.Value
FROM #sel s
JOIN es.[Rule] r            ON r.RuleCode = s.RuleCode
JOIN dm.TreeRuleCondition c ON c.LeafID   = s.LeafID;

INSERT INTO es.Rule_Condition (Rule_ID, ConditionNo, FactCode, Operator, Value)
SELECT r.Rule_ID,
       m.MaxNo + v.Seq,
       v.FactCode, v.Operator,
       CASE WHEN v.FactCode = N'POLLUTANT' THEN @KeyPollutants ELSE v.Value END
FROM #sel s
JOIN es.[Rule] r ON r.RuleCode = s.RuleCode
CROSS APPLY (SELECT ISNULL(MAX(ConditionNo), 0) AS MaxNo FROM es.Rule_Condition x WHERE x.Rule_ID = r.Rule_ID) m
CROSS APPLY (VALUES
    (1, N'POLLUTANT',   N'IN', N''),
    -- індекс у межах [0.3333; 3] або невідомий (умова на TREND_INDEX не спрацьовувала б для NULL)
    (2, N'TREND_RANGE', N'=',  N'NORMAL')
) AS v (Seq, FactCode, Operator, Value);

/* ---------- 5. Калібрування: чи відповідає рівень упевненості реальній точності ---------- */
SELECT CASE ConfLevel WHEN N'HIGH' THEN N'1. Висока (>= 0.70)'
                      WHEN N'MEDIUM' THEN N'2. Середня (0.55–0.70)'
                      ELSE N'3. Низька (< 0.55)' END                         AS ConfidenceLevel,
       COUNT(*)                                                              AS Leaves,
       SUM(TestSupport)                                                      AS TestCases,
       CAST(SUM(TestSupport) * 100.0 / SUM(SUM(TestSupport)) OVER () AS DECIMAL(5,1)) AS TestCases_pct,
       CAST(SUM(Probability * Support) / SUM(Support) AS DECIMAL(4,3))       AS AvgProbability_Train,
       CAST(SUM(TestAccuracy * TestSupport) / SUM(TestSupport) AS DECIMAL(4,3)) AS Accuracy_Test
FROM #sel
GROUP BY ConfLevel
ORDER BY 1;

/* ---------- 6. Перенесені правила за класом і рівнем ---------- */
SELECT ForecastClass,
       CASE WHEN Confidence >= 0.70 THEN N'Висока' WHEN Confidence >= 0.55 THEN N'Середня' ELSE N'Низька' END AS ConfidenceLevel,
       COUNT(*) AS Rules
FROM es.[Rule]
WHERE KnowledgeSource = N'DATA_MINING' AND Category = N'FORECAST'
GROUP BY ForecastClass,
         CASE WHEN Confidence >= 0.70 THEN N'Висока' WHEN Confidence >= 0.55 THEN N'Середня' ELSE N'Низька' END
ORDER BY ForecastClass, ConfidenceLevel;
GO

PRINT 'Decision tree rules loaded. Run EXEC es.usp_RunInference to apply them.';
