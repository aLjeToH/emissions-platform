/* =====================================================================
   Data Mining — 7. КЛАСТЕРИ В БАЗІ ЗНАНЬ ЕС

   1. Назви кластерів (за результатами аналізу профілів).
   2. Правило CL7 — єдине правило на основі кластерів, що пройшло часову перевірку
      (кластери за 2007–2016, перевірка на 2017–2022; dm.ClusterRuleValidation).
      Гіпотези CL3, CL4, CL5 відхилено і до бази знань не включено.

   Передумови: DM_04_Clustering.py, DM_06_ClusterTemporalValidation.py,
               ES_01–ES_03 (структура з полем ClusterCode і фактом CLUSTER).
   Після скрипту: EXEC es.usp_RunInference.
   ===================================================================== */

USE EEA_Industrial_DW_1f;
GO
SET NOCOUNT ON;

/* ---------- 1. Назви кластерів ---------- */
UPDATE p SET ClusterName_UA = v.Name_UA
FROM dm.ClusterProfile p
JOIN (VALUES
    (N'K1', N'Багатокомпонентні джерела з інструментальним моніторингом'),
    (N'K2', N'Великі джерела з розрахунковим обліком'),
    (N'K3', N'Малі стабільні джерела'),
    (N'K4', N'Джерела з частим зростанням викидів'),
    (N'K5', N'Джерела з частим зниженням викидів'),
    (N'K6', N'Домінуючі джерела галузі'),
    (N'K7', N'Об''єкти з систематичними аварійними викидами')
) AS v (ClusterCode, Name_UA) ON v.ClusterCode = p.ClusterCode;

/* ---------- 2. Правило CL7 ---------- */
DELETE FROM es.[Rule] WHERE KnowledgeSource = N'DATA_MINING' AND RuleCode LIKE N'CL%';

DECLARE @P FLOAT, @N INT, @PO FLOAT, @Lift FLOAT, @Z FLOAT, @PStar FLOAT, @LiftStar FLOAT;

SELECT @P = P_Cluster, @N = N_Cluster, @PO = P_Others, @Lift = Lift, @Z = Z
FROM dm.ClusterRuleValidation
WHERE TestCode = N'CL7' AND Validation LIKE N'Out-of-time%';

SELECT @PStar = P_Cluster, @LiftStar = Lift
FROM dm.ClusterRuleValidation
WHERE TestCode = N'CL7*' AND Validation LIKE N'Out-of-time%';

INSERT INTO es.[Rule] (RuleCode, RuleType, Category, Description_UA, PriorityRank, PriorityShift,
                       Recommendation_UA, Explanation_UA, KnowledgeSource, SourceReference, Confidence, Support)
VALUES (
    N'CL7', N'MODIFIER', N'SAFETY',
    N'Підприємство з систематичними аварійними викидами (кластер K7)',
    NULL, 1,
    N'Провести комплексний аудит технологічної безпеки і системи запобігання аваріям незалежно від наявності аварій у поточному році.',
    N'підприємство належить до кластера K7 «Об''єкти з систематичними аварійними викидами»: '
      + N'на нових даних аварія наступного року в ' + CONVERT(NVARCHAR(10), CAST(@P * 100 AS DECIMAL(5,1)))
      + N'% випадків проти ' + CONVERT(NVARCHAR(10), CAST(@PO * 100 AS DECIMAL(5,1)))
      + N'% в інших — пріоритет підвищено на 1 рівень',
    N'DATA_MINING',
    N'K-means (k = 7) за поведінковими профілями підприємств; часова перевірка: кластери 2007–2016, '
      + N'перевірка 2017–2022: lift = ' + CONVERT(NVARCHAR(10), CAST(@Lift AS DECIMAL(6,1)))
      + N', z = ' + CONVERT(NVARCHAR(10), CAST(@Z AS DECIMAL(6,1)))
      + N'; без аварії в поточному році: імовірність ' + CONVERT(NVARCHAR(10), CAST(@PStar * 100 AS DECIMAL(5,1)))
      + N'%, lift = ' + CONVERT(NVARCHAR(10), CAST(@LiftStar AS DECIMAL(6,1))),
    CAST(@P AS DECIMAL(5,4)),
    @N
);

INSERT INTO es.Rule_Condition (Rule_ID, ConditionNo, FactCode, Operator, Value)
SELECT Rule_ID, 1, N'CLUSTER', N'=', N'K7'
FROM es.[Rule] WHERE RuleCode = N'CL7';
GO

/* ---------- Перевірка ---------- */
SELECT ClusterCode, Facilities, ClusterName_UA, AutoLabel, TopSectors
FROM dm.ClusterProfile
ORDER BY ClusterCode;

SELECT r.RuleCode, r.Category, r.PriorityShift, r.Confidence, r.Support, r.KnowledgeSource,
       r.Explanation_UA, r.SourceReference
FROM es.[Rule] r
WHERE r.RuleCode = N'CL7';

PRINT 'Cluster names and rule CL7 loaded. Run EXEC es.usp_RunInference.';
