# EU Emissions Platform

[![CI](https://github.com/aLjeToH/emissions-platform/actions/workflows/ci.yml/badge.svg)](https://github.com/aLjeToH/emissions-platform/actions/workflows/ci.yml)

REST API (ASP.NET Core, .NET 10) for industrial emissions of EU facilities and for the conclusions of a rule-based **expert system**: priority of environmental control, next-year forecast and an explanation of every conclusion.

The project is built on top of my master's thesis (NUBiP): a SQL Server data warehouse of EEA Industrial Reporting data (2007–2022), an expert system in T-SQL with 64 production rules (normative, expert and data-mining rules) and Python data mining (decision tree, k-means). The API **does not rewrite the inference logic in C#**: it calls the thesis stored procedure and reads its results.

> Status: backend done (stages 0–4). Frontend (React + TypeScript) is the next stage.

## What it does

| Area | Endpoints (`/api/v1`) | Access |
|---|---|---|
| Reference lists | `countries`, `sectors`, `pollutants`, `years` | everyone |
| Facilities | search with filters and paging, card, yearly emissions | everyone |
| Statistics | top emitters, sector share, country trend, map points | everyone |
| Expert system | conclusions list, summary by priority, case details with fired rules | Analyst, Admin |
| Analysis runs | `POST /analysis-runs` → 202, background queue, status | Analyst, Admin |
| Knowledge base | rules (edit EXPERT rules with `RowVersion`, switch any rule on/off), audit log | Admin |
| Users | list, change roles | Admin |
| Auth | register, login, refresh, logout, me | — |
| Service | `GET /health`, Swagger at `/swagger` | everyone |

## Architecture

```
            ┌──────────────────────── Emissions.Api ─────────────────────────┐
 HTTP ───▶  │ controllers · JWT · rate limiting · ProblemDetails · Swagger   │
            └───────────────┬────────────────────────────────────────────────┘
                            │ interfaces, DTOs, validators
            ┌───────────────▼─────────── Emissions.Application ──────────────┐
            │ query/service interfaces · FluentValidation · DTOs             │
            └───────────────┬────────────────────────────────────────────────┘
                            │ implemented by
            ┌───────────────▼────────── Emissions.Infrastructure ────────────┐
            │ EF Core (scaffolded thesis DB, code-first [app]) · Dapper      │
            │ Identity + JWT · background queue · cache decorators           │
            └───────────────┬────────────────────────────────────────────────┘
                            ▼
   SQL Server: thesis schemas dbo / es / dm (read, rules write)  +  [app] (migrations)

 Emissions.Domain: entities and rules without EF/ASP.NET (analysis run state machine, rule edit policy)
```

Dependencies point inwards (Api → Application → Domain; Infrastructure implements Application). Architecture tests check it.

Key decisions:

- **Two DbContexts.** The thesis database is mapped database-first and has **no migrations**, so nothing can change thesis tables by accident. Everything new lives in schema `app` (Identity, refresh tokens, analysis runs, rule audit) with EF Core migrations.
- **EF Core for simple reads and writes, Dapper for heavy aggregations** over ~635k fact rows and for calling the inference procedure.
- **Analysis runs** go through an in-memory `Channel` and one `BackgroundService` (one run at a time); a filtered unique index allows one active run per year (`409`). Runs left unfinished by a restart are marked failed.
- **Optimistic concurrency** on rules (`RowVersion` → `409`); the rule change and its audit entry are written in one transaction shared by both DbContexts.
- **Refresh tokens** are stored as SHA-256 hashes, rotated on every use; reuse of a spent token revokes all tokens of the user.
- **Cache** (statistics, summaries) is dropped per year after a successful analysis run.

## Run with Docker

Requirements: Docker Desktop (or Docker Engine with Compose).

```bash
cp .env.example .env     # then change the values
docker compose up --build
```

- Web app: http://localhost:3000 (React + nginx; nginx also proxies `/api` to the API)
- Swagger: http://localhost:8080/swagger
- Health: http://localhost:8080/health
- SQL Server (optional, e.g. SSMS): `localhost,14333`

`docker compose` starts SQL Server 2022, fills a **demo database** (job `db-init`, ~20 s) and starts the API. The demo contains facilities of **Poland, Austria and Hungary**, releases 2017–2022 (1,959 facilities, ~20k fact rows), the full knowledge base, and conclusions for 2020–2022 computed by the thesis procedure.

Demo users (password = `DEMO_PASSWORD` from your `.env`):

| User | Role |
|---|---|
| `analyst@demo.local` | Analyst |
| `admin@demo.local` | Admin |

The SQL Server container uses the Developer edition (`ACCEPT_EULA=Y`): free for development and testing only.

### Example requests

```bash
# top NOx emitters 2022
curl "http://localhost:8080/api/v1/stats/top-emitters?year=2022&pollutant=NOX&limit=5"

# login, then the conclusion for the Bełchatów power plant (facility 88920)
TOKEN=$(curl -s -X POST http://localhost:8080/api/v1/auth/login \
  -H "Content-Type: application/json" \
  -d '{"email":"analyst@demo.local","password":"<DEMO_PASSWORD>"}' | jq -r .accessToken)
curl -H "Authorization: Bearer $TOKEN" http://localhost:8080/api/v1/assessments/88920/NOX/2022

# run the expert system for 2021 (202 Accepted + Location)
curl -i -X POST -H "Authorization: Bearer $TOKEN" -H "Content-Type: application/json" \
  -d '{"year":2021}' http://localhost:8080/api/v1/analysis-runs
```

## Run locally (full thesis database)

Requirements: .NET SDK 10, SQL Server with the thesis database `EEA_Industrial_DW_1f`.

```bash
dotnet tool restore
cd src/Emissions.Api
dotnet user-secrets set "ConnectionStrings:EmissionsDw" "Server=.;Database=EEA_Industrial_DW_1f;Trusted_Connection=True;TrustServerCertificate=True"
dotnet user-secrets set "Jwt:SigningKey" "<random string, at least 32 characters>"
cd ../..
dotnet dotnet-ef database update --context AppDbContext --project src/Emissions.Infrastructure --startup-project src/Emissions.Api
dotnet run --project src/Emissions.Api
```

The API never migrates the database by itself. Changes to thesis objects are versioned scripts in `db/thesis-changes/` (originals in `docs/thesis-sql/`).

## Tests

```bash
dotnet test Emissions.slnx
```

- **Unit tests** (96): validators, domain rules (analysis run states, rule edit policy), cache, architecture.
- **Integration tests** (15): the real API (`WebApplicationFactory`) against SQL Server in Docker (**Testcontainers**) filled by the same seed script as Docker Compose: auth and roles (401/403), paging and filters, validation, rule edit with audit and `RowVersion` conflict, analysis runs, statistics, conclusions. Need a running Docker.
- Coverage of `Emissions.Application`: ~97 % (unit + integration).

CI (GitHub Actions) builds with warnings as errors, checks that the seed schema matches the EF Core migrations and runs all tests on every push and pull request.

## Tech stack

.NET 10 (LTS), ASP.NET Core Web API, EF Core 10, Dapper, ASP.NET Core Identity + JWT, FluentValidation, Serilog, Swashbuckle, built-in rate limiting, `IMemoryCache`, `BackgroundService` + `Channel`, xUnit, Testcontainers, Docker, GitHub Actions. SQL Server 2022.

Deviations from the original specification: **.NET 10 / EF Core 10** instead of .NET 8 (support of .NET 8 ended in November 2026); test assertions use xUnit `Assert` instead of FluentAssertions (version 8 has a commercial licence).

## Data source and licence

Emission data: **European Environment Agency (EEA)** — *Industrial Reporting under the Industrial Emissions Directive 2010/75/EU and European Pollutant Release and Transfer Register Regulation (EC) No 166/2006*, version 10.0 (December 2023), 2007–2022.

- Dataset: https://www.eea.europa.eu/en/datahub/datahubitem-view/9405f714-8015-4b5b-a63c-280b82861b3d
- Version 10 (tabular data): https://sdi.eea.europa.eu/catalogue/srv/api/records/63a14e09-d1f5-490d-80cf-6921e4e69551?language=eng

The repository contains only a small extract (`db/seed/02_data.sql`, generated by `db/seed/generate-seed.cs`), reused with attribution; the full data is not committed. Coverage differs by country and year in version 10 (e.g. Slovakia and Czechia have no or incomplete data for recent years), which is why the demo uses Poland, Austria and Hungary. Newer versions of the dataset exist; the thesis and this project use version 10.
