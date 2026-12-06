/* =====================================================================
   dm tables used by the API and the inference procedure.

   In the thesis these tables are written by the Python data-mining scripts
   (DM_04_Clustering.py); there is no SQL script for them. The definitions
   below match the live thesis database (checked on 2026-12-06).
   Only the two tables needed at run time are created:
     dm.FacilityCluster  — cluster of each facility (read by es.usp_RunInference)
     dm.ClusterProfile   — cluster names (read by es.v_Assessment)
   ===================================================================== */

USE EEA_Industrial_DW_1f;
GO

IF SCHEMA_ID('dm') IS NULL EXEC('CREATE SCHEMA dm');
GO

DROP TABLE IF EXISTS dm.FacilityCluster;
DROP TABLE IF EXISTS dm.ClusterProfile;
GO

CREATE TABLE dm.FacilityCluster (
    Facility_SK       INT           NOT NULL PRIMARY KEY,
    ClusterCode       NVARCHAR(10)  NOT NULL,
    DistanceToCentre  FLOAT         NULL
);

CREATE TABLE dm.ClusterProfile (
    ClusterCode      NVARCHAR(10)  NOT NULL PRIMARY KEY,
    Facilities       INT           NOT NULL,
    AutoLabel        NVARCHAR(400) NULL,
    ClusterName_UA   NVARCHAR(200) NULL,
    AvgSizeQuintile  FLOAT         NULL,
    ShareIncrease    FLOAT         NULL,
    ShareDecrease    FLOAT         NULL,
    Volatility       FLOAT         NULL,
    ShareKeySource   FLOAT         NULL,
    ShareAccident    FLOAT         NULL,
    ShareMeasured    FLOAT         NULL,
    LogPollutants    FLOAT         NULL,
    YearsReported    FLOAT         NULL,
    TopSectors       NVARCHAR(400) NULL
);
GO
