/* =====================================================================
   EEA_Industrial_DW_1f — структура сховища (v3)

   v2:
   - UNIQUE-обмеження на бізнес-ключі всіх вимірів;
   - Dim_Method: ієрархія MethodType (M / C / E) -> MethodCode;
   - Dim_Medium: атрибут FlowType (Release / Transfer).

   v3:
   - Dim_Activity: лише E-PRTR Annex I (74 коди) + рівень сектору
     (ієрархія Sector -> Activity) + ClassificationScheme;
   - новий вимір Dim_EconomicActivity (NACE Rev.2) з ClassificationScheme —
     галузеву класифікацію можна замінити/доповнити (NAICS, КВЕД, ISIC)
     без зміни факту;
   - Dim_Facility посилається на обидва виміри.
   ===================================================================== */

USE EEA_Industrial_DW_1f;
GO

-- Видалення факту
IF OBJECT_ID('dbo.Fact_Pollutant_Releases', 'U') IS NOT NULL DROP TABLE dbo.Fact_Pollutant_Releases;

-- Видалення вимірів
IF OBJECT_ID('dbo.Dim_Facility', 'U')         IS NOT NULL DROP TABLE dbo.Dim_Facility;
IF OBJECT_ID('dbo.Dim_Site', 'U')             IS NOT NULL DROP TABLE dbo.Dim_Site;
IF OBJECT_ID('dbo.Dim_Medium', 'U')           IS NOT NULL DROP TABLE dbo.Dim_Medium;
IF OBJECT_ID('dbo.Dim_Method', 'U')           IS NOT NULL DROP TABLE dbo.Dim_Method;
IF OBJECT_ID('dbo.Dim_Activity', 'U')         IS NOT NULL DROP TABLE dbo.Dim_Activity;
IF OBJECT_ID('dbo.Dim_EconomicActivity', 'U') IS NOT NULL DROP TABLE dbo.Dim_EconomicActivity;
IF OBJECT_ID('dbo.Dim_Pollutant', 'U')        IS NOT NULL DROP TABLE dbo.Dim_Pollutant;
IF OBJECT_ID('dbo.Dim_Date', 'U')             IS NOT NULL DROP TABLE dbo.Dim_Date;
GO

/* ---------------------------- Виміри ---------------------------- */

CREATE TABLE dbo.Dim_Date (
    Date_SK     INT  PRIMARY KEY,          -- YYYYMMDD
    FullDate    DATE NOT NULL,
    Year        INT  NOT NULL,
    Quarter     INT  NOT NULL,
    Month       INT  NOT NULL,
    DayOfMonth  INT  NOT NULL
);

CREATE TABLE dbo.Dim_Pollutant (
    Pollutant_SK   INT IDENTITY(1,1) PRIMARY KEY,
    PollutantCode  NVARCHAR(50)  NOT NULL,
    PollutantName  NVARCHAR(255) NULL,
    CONSTRAINT UQ_Dim_Pollutant_Code UNIQUE (PollutantCode)
);

-- Екологічно значуща діяльність (E-PRTR Annex I): Sector -> Activity
CREATE TABLE dbo.Dim_Activity (
    Activity_SK           INT IDENTITY(1,1) PRIMARY KEY,
    ClassificationScheme  NVARCHAR(50)  NOT NULL,   -- 'E-PRTR Annex I'
    SectorCode            NVARCHAR(10)  NOT NULL,   -- 1..9
    SectorName            NVARCHAR(255) NOT NULL,
    ActivityCode          NVARCHAR(50)  NOT NULL,   -- напр. 1(c), 7(a)(i)
    ActivityName          NVARCHAR(MAX) NULL,
    CONSTRAINT UQ_Dim_Activity UNIQUE (ClassificationScheme, ActivityCode)
);

-- Галузь економіки (NACE Rev.2; за потреби NAICS, КВЕД, ISIC)
CREATE TABLE dbo.Dim_EconomicActivity (
    EconomicActivity_SK      INT IDENTITY(1,1) PRIMARY KEY,
    ClassificationScheme     NVARCHAR(50)  NOT NULL,   -- 'NACE Rev.2'
    EconomicActivityCode     NVARCHAR(255) NOT NULL,   -- напр. 20.16
    EconomicActivityName     NVARCHAR(MAX) NULL,
    CONSTRAINT UQ_Dim_EconomicActivity UNIQUE (ClassificationScheme, EconomicActivityCode)
);

CREATE TABLE dbo.Dim_Method (
    Method_SK       INT IDENTITY(1,1) PRIMARY KEY,
    MethodTypeCode  NVARCHAR(50)  NOT NULL,  -- M / C / E
    MethodTypeName  NVARCHAR(255) NULL,
    MethodCode      NVARCHAR(50)  NOT NULL,  -- класифікація або 'NONE'
    MethodName      NVARCHAR(MAX) NULL,
    CONSTRAINT UQ_Dim_Method UNIQUE (MethodTypeCode, MethodCode)
);

CREATE TABLE dbo.Dim_Medium (
    Medium_SK   INT IDENTITY(1,1) PRIMARY KEY,
    MediumName  NVARCHAR(50) NOT NULL,       -- Air, Water, Land, Wastewater
    FlowType    NVARCHAR(20) NOT NULL,       -- Release / Transfer
    CONSTRAINT UQ_Dim_Medium_Name UNIQUE (MediumName)
);

CREATE TABLE dbo.Dim_Site (
    Site_SK          INT IDENTITY(1,1) PRIMARY KEY,
    Site_INSPIRE_ID  NVARCHAR(255) NOT NULL,
    SiteName         NVARCHAR(MAX) NULL,
    CountryCode      NVARCHAR(10)  NULL,
    Coordinates_Lat  FLOAT NULL,
    Coordinates_Lon  FLOAT NULL,
    CONSTRAINT UQ_Dim_Site_ID UNIQUE (Site_INSPIRE_ID)
);

CREATE TABLE dbo.Dim_Facility (
    Facility_SK          INT IDENTITY(1,1) PRIMARY KEY,
    Site_SK              INT NOT NULL FOREIGN KEY REFERENCES dbo.Dim_Site(Site_SK),
    Activity_SK          INT NOT NULL FOREIGN KEY REFERENCES dbo.Dim_Activity(Activity_SK),
    EconomicActivity_SK  INT NOT NULL FOREIGN KEY REFERENCES dbo.Dim_EconomicActivity(EconomicActivity_SK),
    Facility_INSPIRE_ID  NVARCHAR(255) NOT NULL,
    FacilityName         NVARCHAR(MAX) NULL,
    ParentCompanyName    NVARCHAR(MAX) NULL,
    City                 NVARCHAR(100) NULL,
    StreetName           NVARCHAR(255) NULL,
    CONSTRAINT UQ_Dim_Facility_ID UNIQUE (Facility_INSPIRE_ID)
);

/* ----------------------------- Факт ----------------------------- */

CREATE TABLE dbo.Fact_Pollutant_Releases (
    Facility_SK   INT NOT NULL FOREIGN KEY REFERENCES dbo.Dim_Facility(Facility_SK),
    Date_SK       INT NOT NULL FOREIGN KEY REFERENCES dbo.Dim_Date(Date_SK),
    Pollutant_SK  INT NOT NULL FOREIGN KEY REFERENCES dbo.Dim_Pollutant(Pollutant_SK),
    Medium_SK     INT NOT NULL FOREIGN KEY REFERENCES dbo.Dim_Medium(Medium_SK),
    Method_SK     INT NOT NULL FOREIGN KEY REFERENCES dbo.Dim_Method(Method_SK),

    Quantity_KG            FLOAT NULL,
    AccidentalQuantity_KG  FLOAT NULL,   -- NULL для Transfer (не застосовується)

    CONSTRAINT PK_Fact_Pollutant_Releases
        PRIMARY KEY (Facility_SK, Date_SK, Pollutant_SK, Medium_SK, Method_SK)
);
GO
