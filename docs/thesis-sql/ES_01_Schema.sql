/* =====================================================================
   Експертна система — 1. СТРУКТУРА
   База: EEA_Industrial_DW_1f, окрема схема [es]

   Складові експертної системи:
     БАЗА ЗНАНЬ
       es.Fact_Definition  — словник фактів, якими оперують правила
       es.KPI_Level        — лінгвістичні рівні KPI (числове значення -> «Зростання», «Ключове джерело»…)
       es.Priority_Level   — шкала висновків (рівні пріоритету)
       es.[Rule]           — правила «ЯКЩО … ТО …» з рекомендацією, поясненням і джерелом знань
       es.Rule_Condition   — умови правил (кон'юнкція, будь-яка кількість умов)
     РОБОЧА ПАМ'ЯТЬ (заповнюється механізмом виведення)
       es.Assessment_Case  — об'єкти оцінювання: підприємство × забруднювач × рік + значення KPI
       es.Case_Fact        — факти про кожен об'єкт (числові KPI, рівні, атрибути)
       es.Rule_Firing      — які правила спрацювали і які обрано після розв'язання конфліктів
       es.Assessment_Result— висновок: пріоритет, рекомендація, пояснення
     ЖУРНАЛ
       es.Inference_Run    — історія запусків механізму виведення

   Скрипт перестворює схему повністю. База знань наповнюється скриптом ES_02.
   ===================================================================== */

USE EEA_Industrial_DW_1f;
GO

IF SCHEMA_ID('es') IS NULL EXEC('CREATE SCHEMA es');
GO

DROP VIEW  IF EXISTS es.v_Assessment;
DROP PROCEDURE IF EXISTS es.usp_RunInference;
DROP TABLE IF EXISTS es.Assessment_Result;
DROP TABLE IF EXISTS es.Rule_Firing;
DROP TABLE IF EXISTS es.Case_Fact;
DROP TABLE IF EXISTS es.Assessment_Case;
DROP TABLE IF EXISTS es.Inference_Run;
DROP TABLE IF EXISTS es.Rule_Condition;
DROP TABLE IF EXISTS es.[Rule];
DROP TABLE IF EXISTS es.KPI_Level;
DROP TABLE IF EXISTS es.Priority_Level;
DROP TABLE IF EXISTS es.Fact_Definition;
GO

/* ============================ БАЗА ЗНАНЬ ============================ */

-- Словник фактів
CREATE TABLE es.Fact_Definition (
    FactCode        NVARCHAR(50)  NOT NULL PRIMARY KEY,
    FactName_UA     NVARCHAR(200) NOT NULL,
    FactType        NVARCHAR(20)  NOT NULL
        CONSTRAINT CK_Fact_Type CHECK (FactType IN (N'NUMBER', N'LEVEL', N'ATTRIBUTE')),
    Description_UA  NVARCHAR(1000) NULL
);

-- Шкала висновків
CREATE TABLE es.Priority_Level (
    PriorityRank     INT           NOT NULL PRIMARY KEY,   -- 0..4
    PriorityCode     NVARCHAR(20)  NOT NULL UNIQUE,
    PriorityName_UA  NVARCHAR(100) NOT NULL,
    Color            NVARCHAR(10)  NULL
);

-- Лінгвістичні рівні KPI: значення > MinExclusive і <= MaxInclusive (NULL = без межі)
CREATE TABLE es.KPI_Level (
    KPI_Level_ID     INT IDENTITY(1,1) PRIMARY KEY,
    FactCode         NVARCHAR(50)  NOT NULL REFERENCES es.Fact_Definition(FactCode),  -- рівень, напр. TREND_LEVEL
    SourceFactCode   NVARCHAR(50)  NOT NULL REFERENCES es.Fact_Definition(FactCode),  -- число, напр. TREND_INDEX
    LevelCode        NVARCHAR(30)  NOT NULL,
    LevelName_UA     NVARCHAR(100) NOT NULL,
    MinExclusive     DECIMAL(18,6) NULL,
    MaxInclusive     DECIMAL(18,6) NULL,
    SortOrder        INT           NOT NULL,
    Justification_UA NVARCHAR(1000) NULL,
    CONSTRAINT UQ_KPI_Level UNIQUE (FactCode, LevelCode)
);

-- Правила
CREATE TABLE es.[Rule] (
    Rule_ID            INT IDENTITY(1,1) PRIMARY KEY,
    RuleCode           NVARCHAR(20)  NOT NULL UNIQUE,
    RuleType           NVARCHAR(20)  NOT NULL
        CONSTRAINT CK_Rule_Type CHECK (RuleType IN (N'BASE', N'MODIFIER')),
        -- BASE     — визначає базовий рівень пріоритету (обирається одне правило)
        -- MODIFIER — коригує рівень і додає рекомендацію (застосовуються всі, що спрацювали)
    Category           NVARCHAR(20)  NOT NULL DEFAULT N'PRIORITY'
        CONSTRAINT CK_Rule_Category CHECK (Category IN (N'PRIORITY', N'SAFETY', N'DATA_QUALITY', N'CONTEXT', N'FORECAST')),
        -- PRIORITY — пріоритет контролю; SAFETY — аварійність;
        -- DATA_QUALITY — перевірка достовірності даних; CONTEXT — уточнення інтерпретації;
        -- FORECAST — прогноз динаміки (правила, видобуті Data Mining)
    Description_UA     NVARCHAR(500) NOT NULL,
    PriorityRank       INT           NULL REFERENCES es.Priority_Level(PriorityRank),
    PriorityShift      INT           NULL,
    ForecastClass      NVARCHAR(20)  NULL,       -- для FORECAST: прогнозований рівень динаміки
    Recommendation_UA  NVARCHAR(1000) NOT NULL,
    Explanation_UA     NVARCHAR(1000) NOT NULL,   -- шаблон; {TREND}, {CONTRIB}, {ACCIDENT} замінюються значеннями
    KnowledgeSource    NVARCHAR(20)  NOT NULL
        CONSTRAINT CK_Rule_Source CHECK (KnowledgeSource IN (N'NORMATIVE', N'EXPERT', N'DATA_MINING')),
    SourceReference    NVARCHAR(500) NULL,
    Confidence         DECIMAL(5,4)  NOT NULL DEFAULT 1.0,   -- для правил Data Mining — ймовірність
    Support            INT           NULL,                   -- для правил Data Mining — кількість випадків
    IsActive           BIT           NOT NULL DEFAULT 1,
    CreatedAt          DATETIME2(0)  NOT NULL DEFAULT SYSDATETIME(),
    CONSTRAINT CK_Rule_Conclusion CHECK (
        (RuleType = N'BASE'     AND PriorityRank  IS NOT NULL) OR
        (RuleType = N'MODIFIER' AND PriorityShift IS NOT NULL))
);

-- Умови правил (усі умови правила поєднуються через І)
CREATE TABLE es.Rule_Condition (
    Rule_ID      INT           NOT NULL REFERENCES es.[Rule](Rule_ID) ON DELETE CASCADE,
    ConditionNo  INT           NOT NULL,
    FactCode     NVARCHAR(50)  NOT NULL REFERENCES es.Fact_Definition(FactCode),
    Operator     NVARCHAR(5)   NOT NULL
        CONSTRAINT CK_Cond_Op CHECK (Operator IN (N'=', N'<>', N'IN', N'>', N'>=', N'<', N'<=')),
    Value        NVARCHAR(400) NOT NULL,   -- для IN — список через кому
    CONSTRAINT PK_Rule_Condition PRIMARY KEY (Rule_ID, ConditionNo)
);

/* ========================== ЖУРНАЛ ЗАПУСКІВ ========================== */

CREATE TABLE es.Inference_Run (
    Run_ID        INT IDENTITY(1,1) PRIMARY KEY,
    StartedAt     DATETIME2(0) NOT NULL,
    FinishedAt    DATETIME2(0) NULL,
    YearFrom      INT NULL,
    YearTo        INT NULL,
    ActiveRules   INT NULL,
    CasesCount    INT NULL,
    FactsCount    INT NULL,
    FiringsCount  INT NULL
);

/* ========================== РОБОЧА ПАМ'ЯТЬ ========================== */

CREATE TABLE es.Assessment_Case (
    Case_ID           BIGINT IDENTITY(1,1) PRIMARY KEY,
    Run_ID            INT          NOT NULL,
    Facility_SK       INT          NOT NULL,
    Pollutant_SK      INT          NOT NULL,
    [Year]            INT          NOT NULL,
    CountryCode       NVARCHAR(10) NULL,
    Activity_SK       INT          NOT NULL,
    ActivityCode      NVARCHAR(50) NULL,
    SectorCode        NVARCHAR(10) NULL,
    PollutantCode     NVARCHAR(50) NULL,
    Release_KG        FLOAT        NULL,
    Accidental_KG     FLOAT        NULL,
    Baseline3Y_KG     FLOAT        NULL,
    TrendIndex        FLOAT        NULL,
    AccidentalShare   FLOAT        NULL,
    ContributionShare FLOAT        NULL,
    GroupFacilities   INT          NULL,   -- кількість підприємств того ж виду діяльності в країні
    SizeClass         NVARCHAR(5)  NULL,   -- квінтиль викидів у межах забруднювача і року: XS..XL
    MethodType        NVARCHAR(10) NULL,   -- переважний метод визначення: M / C / E
    HistoryBand       NVARCHAR(10) NULL,   -- тривалість звітності: H1_2 / H3_5 / H6P
    GroupBand         NVARCHAR(10) NULL,   -- кількість підприємств галузі: G1 / G2_5 / G6_20 / G21P
    ClusterCode       NVARCHAR(10) NULL,   -- кластер підприємства (dm.FacilityCluster, Data Mining)
    CONSTRAINT UQ_Assessment_Case UNIQUE (Facility_SK, Pollutant_SK, [Year])
);

CREATE TABLE es.Case_Fact (
    Case_ID    BIGINT        NOT NULL,
    FactCode   NVARCHAR(50)  NOT NULL,
    FactValue  NVARCHAR(400) NOT NULL,
    NumValue   FLOAT         NULL,
    CONSTRAINT PK_Case_Fact PRIMARY KEY (Case_ID, FactCode)
);
CREATE INDEX IX_Case_Fact_Code ON es.Case_Fact (FactCode, FactValue) INCLUDE (NumValue);

CREATE TABLE es.Rule_Firing (
    Case_ID     BIGINT NOT NULL,
    Rule_ID     INT    NOT NULL,
    IsSelected  BIT    NOT NULL DEFAULT 0,
    CONSTRAINT PK_Rule_Firing PRIMARY KEY (Case_ID, Rule_ID)
);

CREATE TABLE es.Assessment_Result (
    Case_ID            BIGINT        NOT NULL PRIMARY KEY,
    BaseRule_ID        INT           NULL,
    BasePriorityRank   INT           NOT NULL,
    PriorityShift      INT           NOT NULL,
    FinalPriorityRank  INT           NOT NULL,
    DataCheckRequired  BIT           NOT NULL DEFAULT 0,
    ForecastClass      NVARCHAR(20)  NULL,
    ForecastProbability FLOAT        NULL,
    RulesFired       NVARCHAR(200) NULL,
    Recommendation_UA  NVARCHAR(MAX) NULL,
    Explanation_UA     NVARCHAR(MAX) NULL
);
GO

PRINT 'Expert system schema created';
