#!/bin/bash
# Creates and fills the demo database in the SQL Server container (docker compose service "db-init").
#
# Order:
#   1. thesis schema from the reference scripts (docs/thesis-sql) + dm tables (db/seed/01_dm_tables.sql)
#   2. agreed thesis changes (db/thesis-changes: RowVersion, year-scoped inference procedure)
#   3. demo data (db/seed/02_data.sql: PL, AT, HU, releases 2017-2022, knowledge base, clusters)
#   4. conclusions 2020-2022 computed by es.usp_RunInference (not copied)
#   5. application schema [app] (db/seed/03_app_schema.sql, generated from the EF Core migrations)
#   6. SQL login for the API (when API_DB_PASSWORD is set)
# Demo users are created by the API at startup (DemoUsers section).
#
# Safe to run again: if the database already exists, nothing is done.
set -euo pipefail

SQL_HOST="${SQL_HOST:-db}"
DB_NAME="EEA_Industrial_DW_1f"
ROOT="${SEED_ROOT:-/seed}"
SQLCMD=(/opt/mssql-tools18/bin/sqlcmd -S "$SQL_HOST" -U sa -P "$MSSQL_SA_PASSWORD" -C -b -I -f 65001)

echo "Waiting for SQL Server at $SQL_HOST..."
for attempt in $(seq 1 60); do
    if "${SQLCMD[@]}" -Q "SELECT 1" > /dev/null 2>&1; then
        break
    fi
    if [ "$attempt" -eq 60 ]; then
        echo "SQL Server did not become ready in time." >&2
        exit 1
    fi
    sleep 2
done

exists=$("${SQLCMD[@]}" -h -1 -W -Q "SET NOCOUNT ON; SELECT COUNT(*) FROM sys.databases WHERE name = N'$DB_NAME'")
if [ "$(echo "$exists" | tr -d '[:space:]')" != "0" ]; then
    echo "Database $DB_NAME already exists: nothing to do."
    exit 0
fi

run() {
    echo "  -> $1"
    "${SQLCMD[@]}" -i "$ROOT/$1" > /dev/null
}

echo "Creating database $DB_NAME (collation as in the thesis database)..."
"${SQLCMD[@]}" -Q "CREATE DATABASE [$DB_NAME] COLLATE Cyrillic_General_CI_AS"

echo "Thesis schema..."
run docs/thesis-sql/DW_01_Tables.sql
run db/seed/01_dm_tables.sql
run docs/thesis-sql/ES_01_Schema.sql
run docs/thesis-sql/ES_03_InferenceEngine.sql
run docs/thesis-sql/ES_05_ReportView.sql

echo "Agreed changes to the thesis objects..."
run db/thesis-changes/001_Rule_RowVersion.sql
run db/thesis-changes/002_RunInference_YearScoped.sql

echo "Demo data (EEA Industrial Reporting v10 extract)..."
run db/seed/02_data.sql

echo "Expert system: conclusions for 2020-2022..."
"${SQLCMD[@]}" -d "$DB_NAME" -Q "EXEC es.usp_RunInference @YearFrom = 2020, @YearTo = 2022" > /dev/null

echo "Application schema [app]..."
"${SQLCMD[@]}" -d "$DB_NAME" -i "$ROOT/db/seed/03_app_schema.sql" > /dev/null

# The API does not connect as sa. Its login owns only this database: db_owner is needed because
# es.usp_RunInference uses TRUNCATE TABLE (requires ALTER), but the login cannot manage the server
# or see other databases.
if [ -n "${API_DB_PASSWORD:-}" ]; then
    echo "Login for the API (emissions_api, db_owner of $DB_NAME only)..."
    "${SQLCMD[@]}" -v ApiPassword="$API_DB_PASSWORD" -Q "
        CREATE LOGIN emissions_api WITH PASSWORD = N'\$(ApiPassword)', DEFAULT_DATABASE = [$DB_NAME], CHECK_POLICY = ON;
        USE [$DB_NAME];
        CREATE USER emissions_api FOR LOGIN emissions_api;
        ALTER ROLE db_owner ADD MEMBER emissions_api;" > /dev/null
fi

"${SQLCMD[@]}" -d "$DB_NAME" -h -1 -W -Q "SET NOCOUNT ON;
SELECT 'facilities: ' + CAST(COUNT(*) AS varchar(10)) FROM dbo.Dim_Facility;
SELECT 'fact rows:  ' + CAST(COUNT(*) AS varchar(10)) FROM dbo.Fact_Pollutant_Releases;
SELECT 'rules:      ' + CAST(COUNT(*) AS varchar(10)) FROM es.[Rule];
SELECT 'cases:      ' + CAST(COUNT(*) AS varchar(10)) FROM es.Assessment_Case;"

echo "Demo database is ready."
