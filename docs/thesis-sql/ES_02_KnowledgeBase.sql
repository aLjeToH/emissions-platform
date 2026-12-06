/* =====================================================================
   Експертна система — 2. БАЗА ЗНАНЬ (нормативні та експертні правила)

   Скрипт можна запускати повторно: він оновлює словники і перезаписує
   правила з джерелом NORMATIVE / EXPERT. Правила DATA_MINING не чіпає.
   ===================================================================== */

USE EEA_Industrial_DW_1f;
GO
SET NOCOUNT ON;

/* ------------------------- 1. Словник фактів ------------------------- */
MERGE es.Fact_Definition AS t
USING (VALUES
    (N'TREND_INDEX',    N'Індекс динаміки викидів',             N'NUMBER',
        N'Викиди поточного року / середнє за 3 попередні роки'),
    (N'ACCIDENT_SHARE', N'Частка аварійних викидів, %',         N'NUMBER',
        N'Аварійні викиди / загальні викиди × 100'),
    (N'CONTRIB_SHARE',  N'Внесок у викиди галузі країни, %',    N'NUMBER',
        N'Викиди підприємства / викиди всіх підприємств того ж виду діяльності в країні × 100'),
    (N'GROUP_SIZE',     N'Кількість підприємств галузі в країні', N'NUMBER',
        N'Кількість підприємств того ж виду діяльності в країні, що звітували про цей забруднювач у цьому році'),
    (N'TREND_LEVEL',    N'Динаміка викидів',                    N'LEVEL',  NULL),
    (N'ACCIDENT_LEVEL', N'Рівень аварійності',                  N'LEVEL',  NULL),
    (N'CONTRIB_LEVEL',  N'Значущість джерела',                  N'LEVEL',  NULL),
    (N'SECTOR',         N'Сектор E-PRTR (код 1–9)',             N'ATTRIBUTE', NULL),
    (N'ACTIVITY',       N'Вид діяльності E-PRTR Annex I',       N'ATTRIBUTE', NULL),
    (N'COUNTRY',        N'Країна (код ISO)',                    N'ATTRIBUTE', NULL),
    (N'POLLUTANT',      N'Забруднювач (код E-PRTR)',            N'ATTRIBUTE', NULL),
    (N'SIZE_CLASS',     N'Розмір джерела (квінтиль)',           N'ATTRIBUTE',
        N'XS..XL — квінтиль викидів серед підприємств, що звітують про той самий забруднювач у тому самому році'),
    (N'METHOD_TYPE',    N'Метод визначення викиду',             N'ATTRIBUTE', N'M — виміряно, C — розраховано, E — оцінено'),
    (N'HISTORY_BAND',   N'Тривалість звітності',                N'ATTRIBUTE', N'H1_2 — 1–2 роки, H3_5 — 3–5 років, H6P — 6 і більше'),
    (N'GROUP_BAND',     N'Кількість підприємств галузі в країні', N'ATTRIBUTE', N'G1, G2_5, G6_20, G21P'),
    (N'CLUSTER',        N'Кластер підприємства',                N'ATTRIBUTE',
        N'Тип поведінки підприємства K1..K7 (кластеризація K-means, dm.FacilityCluster)'),
    (N'TREND_RANGE',    N'Область застосування прогнозу',       N'ATTRIBUTE',
        N'NORMAL — індекс динаміки в межах 0.3333–3 або невідомий; ANOMALY — аномальна зміна викидів')
) AS s (FactCode, FactName_UA, FactType, Description_UA)
ON t.FactCode = s.FactCode
WHEN MATCHED THEN UPDATE SET FactName_UA = s.FactName_UA, FactType = s.FactType, Description_UA = s.Description_UA
WHEN NOT MATCHED THEN INSERT (FactCode, FactName_UA, FactType, Description_UA)
                      VALUES (s.FactCode, s.FactName_UA, s.FactType, s.Description_UA);

/* ---------------------- 2. Шкала висновків ---------------------- */
MERGE es.Priority_Level AS t
USING (VALUES
    (0, N'NO_DATA',  N'Недостатньо даних', N'#BDBDBD'),
    (1, N'LOW',      N'Низький',           N'#4CAF50'),
    (2, N'MODERATE', N'Помірний',          N'#FFEB3B'),
    (3, N'HIGH',     N'Високий',           N'#FF9800'),
    (4, N'CRITICAL', N'Критичний',         N'#F44336')
) AS s (PriorityRank, PriorityCode, PriorityName_UA, Color)
ON t.PriorityRank = s.PriorityRank
WHEN MATCHED THEN UPDATE SET PriorityCode = s.PriorityCode, PriorityName_UA = s.PriorityName_UA, Color = s.Color
WHEN NOT MATCHED THEN INSERT (PriorityRank, PriorityCode, PriorityName_UA, Color)
                      VALUES (s.PriorityRank, s.PriorityCode, s.PriorityName_UA, s.Color);

/* ------------------- 3. Лінгвістичні рівні KPI ------------------- */
DELETE FROM es.KPI_Level;

INSERT INTO es.KPI_Level (FactCode, SourceFactCode, LevelCode, LevelName_UA, MinExclusive, MaxInclusive, SortOrder, Justification_UA)
VALUES
-- Динаміка
(N'TREND_LEVEL', N'TREND_INDEX', N'DECREASE', N'Зниження',  NULL, 0.95, 1,
    N'Зниження щонайменше на 5% відносно середнього за 3 роки; відповідає вимозі стійкого скорочення викидів (EU Zero Pollution Action Plan). Поріг — експертна оцінка.'),
(N'TREND_LEVEL', N'TREND_INDEX', N'STABLE',   N'Стабільно', 0.95, 1.05, 2,
    N'Симетрична зона ±5%: коливання в цих межах вважаються звичайною мінливістю виробництва.'),
(N'TREND_LEVEL', N'TREND_INDEX', N'INCREASE', N'Зростання', 1.05, NULL, 3,
    N'Викиди перевищують середній рівень попередніх 3 років більш ніж на 5%.'),
-- Значущість джерела
(N'CONTRIB_LEVEL', N'CONTRIB_SHARE', N'MINOR',       N'Рядове джерело',  NULL, 20, 1,
    N'Внесок до 20% викидів галузі в країні.'),
(N'CONTRIB_LEVEL', N'CONTRIB_SHARE', N'SIGNIFICANT', N'Значне джерело',  20,   50, 2,
    N'Внесок 20–50%: проміжний рівень, експертна оцінка.'),
(N'CONTRIB_LEVEL', N'CONTRIB_SHARE', N'KEY',         N'Ключове джерело', 50,   NULL, 3,
    N'Внесок понад 50% — критерій «relevant contribution» EEA (Industrial Reporting Metadata v10, розд. 3.3).'),
-- Аварійність
(N'ACCIDENT_LEVEL', N'ACCIDENT_SHARE', N'NONE', N'Аварій немає',          NULL, 0, 1,
    N'Аварійні викиди не зафіксовано.'),
(N'ACCIDENT_LEVEL', N'ACCIDENT_SHARE', N'LOW',  N'Поодинокі інциденти',   0,    2, 2,
    N'Аварійні викиди до 2% загальних. Поріг — експертна оцінка.'),
(N'ACCIDENT_LEVEL', N'ACCIDENT_SHARE', N'HIGH', N'Суттєва аварійність',   2,    NULL, 3,
    N'Аварійні викиди понад 2% загальних; потребує аналізу відповідно до вимог Директиви Seveso III (2012/18/ЄС).');

/* ------------------------------ 4. Правила ------------------------------ */
DELETE FROM es.[Rule] WHERE KnowledgeSource IN (N'NORMATIVE', N'EXPERT');   -- умови видаляються каскадно

DECLARE @RefEEA NVARCHAR(200) = N'EEA Industrial Reporting Metadata v10, розд. 3.3 (поріг внеску 50%)';
DECLARE @RefExp NVARCHAR(200) = N'Експертна оцінка автора; структура показників — ISO 14031';

INSERT INTO es.[Rule] (RuleCode, RuleType, Description_UA, PriorityRank, PriorityShift,
                       Recommendation_UA, Explanation_UA, KnowledgeSource, SourceReference)
VALUES
/* ---- Матриця «значущість × динаміка» ---- */
(N'R01', N'BASE', N'Ключове джерело і зростання викидів', 4, NULL,
 N'Терміново розробити план скорочення викидів, провести аудит ефективності очисного обладнання, включити об''єкт до пріоритетного державного контролю.',
 N'ключове джерело галузі (внесок {CONTRIB}%) зі зростанням викидів (індекс {TREND})',
 N'NORMATIVE', @RefEEA),
(N'R02', N'BASE', N'Ключове джерело, викиди стабільні', 3, NULL,
 N'Розробити заходи зі скорочення викидів, оцінити можливість впровадження найкращих доступних технологій (НДТ/BAT).',
 N'ключове джерело галузі (внесок {CONTRIB}%) без значущого зниження викидів (індекс {TREND})',
 N'NORMATIVE', @RefEEA),
(N'R03', N'BASE', N'Ключове джерело, викиди знижуються', 2, NULL,
 N'Продовжувати моніторинг; ефективні заходи зі скорочення зафіксувати як кращу практику галузі.',
 N'ключове джерело галузі (внесок {CONTRIB}%) зі зниженням викидів (індекс {TREND})',
 N'NORMATIVE', @RefEEA),
(N'R04', N'BASE', N'Значне джерело і зростання викидів', 3, NULL,
 N'Проаналізувати причини зростання викидів і розробити коригувальні заходи.',
 N'значне джерело (внесок {CONTRIB}%) зі зростанням викидів (індекс {TREND})',
 N'EXPERT', @RefExp),
(N'R05', N'BASE', N'Значне джерело, викиди стабільні', 2, NULL,
 N'Планово оцінити потенціал скорочення викидів (НДТ/BAT).',
 N'значне джерело (внесок {CONTRIB}%) зі стабільними викидами (індекс {TREND})',
 N'EXPERT', @RefExp),
(N'R06', N'BASE', N'Значне джерело, викиди знижуються', 1, NULL,
 N'Продовжувати поточну природоохоронну політику, плановий моніторинг.',
 N'значне джерело (внесок {CONTRIB}%) зі зниженням викидів (індекс {TREND})',
 N'EXPERT', @RefExp),
(N'R07', N'BASE', N'Рядове джерело і зростання викидів', 2, NULL,
 N'Відстежувати динаміку викидів, з''ясувати причини зростання.',
 N'рядове джерело (внесок {CONTRIB}%) зі зростанням викидів (індекс {TREND})',
 N'EXPERT', @RefExp),
(N'R08', N'BASE', N'Рядове джерело, викиди стабільні', 1, NULL,
 N'Плановий моніторинг.',
 N'рядове джерело (внесок {CONTRIB}%) зі стабільними викидами (індекс {TREND})',
 N'EXPERT', @RefExp),
(N'R09', N'BASE', N'Рядове джерело, викиди знижуються', 1, NULL,
 N'Динаміка позитивна — достатньо планового моніторингу.',
 N'рядове джерело (внесок {CONTRIB}%) зі зниженням викидів (індекс {TREND})',
 N'EXPERT', @RefExp),

/* ---- Резервні правила: динаміку не визначено (немає даних за попередні роки) ---- */
(N'R10', N'BASE', N'Ключове джерело, динаміка невідома', 3, NULL,
 N'Включити об''єкт до плану контролю як ключове джерело; встановити базовий рівень викидів.',
 N'ключове джерело галузі (внесок {CONTRIB}%), динаміку не визначено — немає даних за попередні роки',
 N'NORMATIVE', @RefEEA),
(N'R11', N'BASE', N'Значне джерело, динаміка невідома', 2, NULL,
 N'Встановити базовий рівень викидів і забезпечити регулярний моніторинг.',
 N'значне джерело (внесок {CONTRIB}%), динаміку не визначено',
 N'EXPERT', @RefExp),
(N'R12', N'BASE', N'Рядове джерело, динаміка невідома', 1, NULL,
 N'Плановий моніторинг.',
 N'рядове джерело (внесок {CONTRIB}%), динаміку не визначено',
 N'EXPERT', @RefExp),

/* ---- Модифікатори: аварійність ---- */
(N'M01', N'MODIFIER', N'Суттєва частка аварійних викидів', NULL, 1,
 N'Провести аудит технологічної безпеки і розслідування причин аварійних викидів (Директива Seveso III).',
 N'суттєва частка аварійних викидів ({ACCIDENT}%) — пріоритет підвищено на 1 рівень',
 N'EXPERT', N'Директива 2012/18/ЄС (Seveso III); поріг 2% — експертна оцінка'),
(N'M02', N'MODIFIER', N'Поодинокі аварійні викиди', NULL, 0,
 N'Проаналізувати причини зафіксованого інциденту.',
 N'зафіксовано аварійні викиди ({ACCIDENT}%)',
 N'EXPERT', N'Директива 2012/18/ЄС (Seveso III)');

-- Категорії модифікаторів аварійності
UPDATE es.[Rule] SET Category = N'SAFETY' WHERE RuleCode IN (N'M01', N'M02');

/* ---- Перевірка достовірності даних і контекст ---- */
INSERT INTO es.[Rule] (RuleCode, RuleType, Category, Description_UA, PriorityRank, PriorityShift,
                       Recommendation_UA, Explanation_UA, KnowledgeSource, SourceReference)
VALUES
(N'A01', N'MODIFIER', N'DATA_QUALITY', N'Аномальне зростання викидів (більш ніж утричі)', NULL, 0,
 N'Перевірити достовірність звітних даних (одиниці виміру, повноту звітності) перед ухваленням управлінських рішень.',
 N'індекс динаміки {TREND}: викиди зросли більш ніж утричі відносно базового рівня — можлива помилка звітності',
 N'NORMATIVE', N'EEA Industrial Reporting Metadata v10, розд. 3.3 (позначення значень у 2–4 рази вищих за типовий рівень)'),
(N'A02', N'MODIFIER', N'DATA_QUALITY', N'Аномальне зниження викидів (більш ніж утричі)', NULL, 0,
 N'Перевірити достовірність звітних даних: різке зниження може бути наслідком помилки одиниць виміру або неповної звітності, а не реального скорочення.',
 N'індекс динаміки {TREND}: викиди знизилися більш ніж утричі відносно базового рівня — можлива помилка звітності',
 N'EXPERT', N'Симетрично до правила A01; EEA Industrial Reporting Metadata v10, розд. 3.2 (виправлення помилок на множник 1000)'),
(N'C01', N'MODIFIER', N'CONTEXT', N'Єдине підприємство галузі в країні', NULL, 0,
 N'Оцінювати значущість об''єкта за абсолютним обсягом викидів, а не за часткою.',
 N'єдине підприємство цього виду діяльності в країні — внесок 100% зумовлений структурою галузі',
 N'EXPERT', N'Обмеження методики внеску EEA для галузей з одним об''єктом');

/* ---------------------------- 5. Умови правил ---------------------------- */
INSERT INTO es.Rule_Condition (Rule_ID, ConditionNo, FactCode, Operator, Value)
SELECT r.Rule_ID, v.ConditionNo, v.FactCode, v.Operator, v.Value
FROM (VALUES
    (N'R01', 1, N'CONTRIB_LEVEL', N'=', N'KEY'),         (N'R01', 2, N'TREND_LEVEL', N'=', N'INCREASE'),
    (N'R02', 1, N'CONTRIB_LEVEL', N'=', N'KEY'),         (N'R02', 2, N'TREND_LEVEL', N'=', N'STABLE'),
    (N'R03', 1, N'CONTRIB_LEVEL', N'=', N'KEY'),         (N'R03', 2, N'TREND_LEVEL', N'=', N'DECREASE'),
    (N'R04', 1, N'CONTRIB_LEVEL', N'=', N'SIGNIFICANT'), (N'R04', 2, N'TREND_LEVEL', N'=', N'INCREASE'),
    (N'R05', 1, N'CONTRIB_LEVEL', N'=', N'SIGNIFICANT'), (N'R05', 2, N'TREND_LEVEL', N'=', N'STABLE'),
    (N'R06', 1, N'CONTRIB_LEVEL', N'=', N'SIGNIFICANT'), (N'R06', 2, N'TREND_LEVEL', N'=', N'DECREASE'),
    (N'R07', 1, N'CONTRIB_LEVEL', N'=', N'MINOR'),       (N'R07', 2, N'TREND_LEVEL', N'=', N'INCREASE'),
    (N'R08', 1, N'CONTRIB_LEVEL', N'=', N'MINOR'),       (N'R08', 2, N'TREND_LEVEL', N'=', N'STABLE'),
    (N'R09', 1, N'CONTRIB_LEVEL', N'=', N'MINOR'),       (N'R09', 2, N'TREND_LEVEL', N'=', N'DECREASE'),
    (N'R10', 1, N'CONTRIB_LEVEL', N'=', N'KEY'),
    (N'R11', 1, N'CONTRIB_LEVEL', N'=', N'SIGNIFICANT'),
    (N'R12', 1, N'CONTRIB_LEVEL', N'=', N'MINOR'),
    (N'M01', 1, N'ACCIDENT_LEVEL', N'=', N'HIGH'),
    (N'M02', 1, N'ACCIDENT_LEVEL', N'=', N'LOW'),
    (N'A01', 1, N'TREND_INDEX',    N'>',  N'3'),
    (N'A02', 1, N'TREND_INDEX',    N'<',  N'0.3333'),
    (N'C01', 1, N'GROUP_SIZE',     N'<=', N'1')
) AS v (RuleCode, ConditionNo, FactCode, Operator, Value)
JOIN es.[Rule] r ON r.RuleCode = v.RuleCode;

/* ----------------------------- Перевірка ----------------------------- */
SELECT r.RuleCode, r.RuleType, r.Category, r.Description_UA,
       pl.PriorityName_UA AS Priority, r.PriorityShift, r.KnowledgeSource,
       STRING_AGG(c.FactCode + N' ' + c.Operator + N' ' + c.Value, N'  І  ')
           WITHIN GROUP (ORDER BY c.ConditionNo) AS Conditions
FROM es.[Rule] r
LEFT JOIN es.Rule_Condition c ON c.Rule_ID = r.Rule_ID
LEFT JOIN es.Priority_Level pl ON pl.PriorityRank = r.PriorityRank
GROUP BY r.RuleCode, r.RuleType, r.Category, r.Description_UA, pl.PriorityName_UA, r.PriorityShift, r.KnowledgeSource
ORDER BY r.RuleCode;

PRINT 'Knowledge base loaded';
