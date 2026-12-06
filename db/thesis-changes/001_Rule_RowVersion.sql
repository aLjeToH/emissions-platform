/* =====================================================================
   001: es.[Rule].RowVersion (optimistic concurrency for PUT /rules/{id})

   Agreed with the author on 2026-12-06.
   - SQL Server fills ROWVERSION automatically on every INSERT/UPDATE.
   - The thesis scripts (ES_02, DM_03, DM_07) insert into es.[Rule] with
     an explicit column list, so the new column does not break them.
   - ES_01_Schema.sql recreates es.[Rule] without this column:
     run this script again after ES_01 if the schema is ever rebuilt.
   Idempotent: safe to run more than once.
   ===================================================================== */

USE EEA_Industrial_DW_1f;
GO

IF COL_LENGTH(N'es.[Rule]', N'RowVersion') IS NULL
    ALTER TABLE es.[Rule] ADD RowVersion ROWVERSION NOT NULL;
GO

/* Rollback:
   ALTER TABLE es.[Rule] DROP COLUMN RowVersion;
*/
