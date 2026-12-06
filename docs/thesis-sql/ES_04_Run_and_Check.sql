/* =====================================================================
   Експертна система — 4. ЗАПУСК І ПЕРЕВІРКА
   Виконувати блоками (виділити блок -> F5).
   ===================================================================== */

USE EEA_Industrial_DW_1f;
GO

/* ---------- 1. Запуск механізму виведення (кілька хвилин) ---------- */
EXEC es.usp_RunInference;
-- або для окремого періоду:
-- EXEC es.usp_RunInference @YearFrom = 2018, @YearTo = 2022;

/* ---------- 2. Розподіл висновків за рівнями пріоритету ---------- */
SELECT pl.PriorityRank, pl.PriorityName_UA, COUNT(*) AS Cases,
       CAST(COUNT(*) * 100.0 / SUM(COUNT(*)) OVER () AS DECIMAL(5,1)) AS Pct
FROM es.Assessment_Result r
JOIN es.Priority_Level pl ON pl.PriorityRank = r.FinalPriorityRank
GROUP BY pl.PriorityRank, pl.PriorityName_UA
ORDER BY pl.PriorityRank;

/* ---------- 3. Частота спрацювання правил (таблиця для роботи) ---------- */
SELECT r.RuleCode, r.Description_UA, r.KnowledgeSource,
       COUNT(rf.Case_ID)                                        AS Fired,
       SUM(CASE WHEN rf.IsSelected = 1 THEN 1 ELSE 0 END)       AS Selected
FROM es.[Rule] r
LEFT JOIN es.Rule_Firing rf ON rf.Rule_ID = r.Rule_ID
GROUP BY r.RuleCode, r.Description_UA, r.KnowledgeSource
ORDER BY r.RuleCode;

/* ---------- 4. Контрольний приклад 1: CELANESE, 2013 ----------
   Очікується: TrendIndex ≈ 0.885, AccidentalShare ≈ 7.27 (як у кубі),
   спрацювання модифікатора M01 (суттєва аварійність).                 */
SELECT [Year], PollutantName, TrendIndex, AccidentalShare, ContributionShare,
       TrendLevel, ContribLevel, AccidentLevel, RulesFired, Priority, Recommendation, Explanation
FROM es.v_Assessment
WHERE Facility_INSPIRE_ID = N'BE.EEA/14757.FACILITY'
  AND [Year] = 2013;

/* ---------- 5. Контрольний приклад 2: Белхатув, NOx, 2022 ----------
   Очікується: ContributionShare ≈ 30.9 (як у Power BI), рівень «Значне джерело». */
SELECT [Year], FacilityName, PollutantName, TrendIndex, ContributionShare,
       TrendLevel, ContribLevel, RulesFired, Priority, Explanation
FROM es.v_Assessment
WHERE FacilityName LIKE N'%Bełchatów%'
  AND PollutantName LIKE N'Nitrogen oxides%'
  AND [Year] = 2022;

/* ---------- 6. Критичні висновки за 2022 рік ---------- */
SELECT TOP (30) CountryCode, FacilityName, ActivityCode, PollutantName,
       CAST(Release_t AS DECIMAL(18,1))          AS Release_t,
       CAST(ContributionShare AS DECIMAL(6,1))   AS Contrib_pct,
       CAST(TrendIndex AS DECIMAL(10,2))         AS TrendIndex,
       RulesFired, Priority, Explanation
FROM es.v_Assessment
WHERE [Year] = 2022 AND FinalPriorityRank = 4
ORDER BY Release_t DESC;

/* ---------- 7. Підозрілі дані (правила A01/A02), 2022 ----------
   Очікується: Stabilimento di Scarlino, хлориди, індекс ≈ 8.1 → A01.   */
SELECT TOP (30) CountryCode, FacilityName, PollutantName,
       CAST(Release_t AS DECIMAL(18,1))  AS Release_t,
       CAST(TrendIndex AS DECIMAL(12,2)) AS TrendIndex,
       RulesFired, Priority, Explanation
FROM es.v_Assessment
WHERE [Year] = 2022 AND DataCheckRequired = 1
ORDER BY Release_t DESC;

/* ---------- 8. Єдині підприємства галузі (правило C01) ---------- */
SELECT TOP (20) CountryCode, FacilityName, ActivityCode, PollutantName,
       CAST(ContributionShare AS DECIMAL(6,1)) AS Contrib_pct,
       GroupFacilities, RulesFired, Priority
FROM es.v_Assessment
WHERE [Year] = 2022 AND RulesFired LIKE N'%C01%'
ORDER BY Release_t DESC;

/* ---------- 9. Прогнози Data Mining: скільки спрацювало ---------- */
SELECT r.RuleCode, r.ForecastClass, r.Confidence,
       COUNT(rf.Case_ID) AS Fired
FROM es.[Rule] r
LEFT JOIN es.Rule_Firing rf ON rf.Rule_ID = r.Rule_ID
WHERE r.KnowledgeSource = N'DATA_MINING'
GROUP BY r.RuleCode, r.ForecastClass, r.Confidence
ORDER BY r.RuleCode;

/* ---------- 10. Приклади висновків з прогнозом зростання, 2022 ---------- */
SELECT TOP (20) CountryCode, FacilityName, ActivityCode, PollutantName,
       SizeClass, TrendLevel, ContribLevel,
       RulesFired, Priority, ForecastClass,
       CAST(ForecastProbability AS DECIMAL(4,2)) AS ForecastProb,
       Explanation
FROM es.v_Assessment
WHERE [Year] = 2022 AND ForecastClass = N'INCREASE'
ORDER BY FinalPriorityRank DESC, Release_t DESC;

/* ---------- 11. Склад бази знань за джерелами ---------- */
SELECT KnowledgeSource, Category, COUNT(*) AS Rules
FROM es.[Rule]
WHERE IsActive = 1
GROUP BY KnowledgeSource, Category
ORDER BY KnowledgeSource, Category;

/* ---------- 12. Правило CL7: підприємства з систематичною аварійністю, 2022 ---------- */
SELECT TOP (20) CountryCode, FacilityName, ActivityCode, PollutantName,
       AccidentLevel, RulesFired, Priority, ClusterName, Explanation
FROM es.v_Assessment
WHERE [Year] = 2022 AND RulesFired LIKE N'%CL7%'
ORDER BY FinalPriorityRank DESC, Release_t DESC;

/* ---------- 13. Розподіл пріоритетів за кластерами, 2022 ---------- */
SELECT ClusterCode, ClusterName, COUNT(*) AS Cases,
       CAST(AVG(CAST(FinalPriorityRank AS FLOAT)) AS DECIMAL(4,2)) AS AvgPriority,
       SUM(CASE WHEN FinalPriorityRank = 4 THEN 1 ELSE 0 END) AS Critical
FROM es.v_Assessment
WHERE [Year] = 2022
GROUP BY ClusterCode, ClusterName
ORDER BY ClusterCode;

/* ---------- 14. Журнал запусків ---------- */
SELECT * FROM es.Inference_Run ORDER BY Run_ID DESC;
