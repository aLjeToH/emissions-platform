# EU Emissions Platform

[![CI](https://github.com/aLjeToH/emissions-platform/actions/workflows/ci.yml/badge.svg)](https://github.com/aLjeToH/emissions-platform/actions/workflows/ci.yml)

REST API (ASP.NET Core, .NET 10) and a React web app for industrial emissions of EU facilities and for the conclusions of a rule-based **expert system**: priority of environmental control, next-year forecast and an explanation of every conclusion.

The project is built on top of my master's thesis (NUBiP): a SQL Server data warehouse of EEA Industrial Reporting data (2007–2022), an expert system in T-SQL with 64 production rules (normative, expert and data-mining rules) and Python data mining (decision tree, k-means). The API **does not rewrite the inference logic in C#**: it calls the thesis stored procedure and reads its results.

| Dashboard | Map | Conclusion (English UI) |
|---|---|---|
| ![Dashboard](docs/screenshots/dashboard.jpg) | ![Map](docs/screenshots/map.jpg) | ![Conclusion](docs/screenshots/assessment-en.jpg) |

Map tiles © [OpenStreetMap](https://www.openstreetmap.org/copyright) contributors.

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

## Web app

React single-page app in `web/`. It works only through the API.

| Page | Access | What it shows |
|---|---|---|
| Dashboard `/` | everyone | year, pollutant and country filters; top-10 facilities, sector share, country trend |
| Map `/map` | everyone | facilities on OpenStreetMap, circle area ∝ releases, click → facility card |
| Facilities `/facilities` | everyone | search, filters, sorting, server paging; filters live in the URL |
| Facility card `/facilities/:id` | everyone / Analyst | details, yearly emissions chart; conclusions for Analyst and Admin |
| Assessments `/assessments` | Analyst, Admin | counts by priority (click filters), cases table, case details with KPIs, forecast, recommendation and fired rules |
| Analysis runs `/analysis-runs` | Analyst, Admin | start a run for a year, status polled every 2.5 s only while a run is active |
| Knowledge base `/rules` | Admin | rules list, edit form for EXPERT rules, on/off switch, `409` conflict message that keeps the user's edits |
| Audit log `/audit` | Admin | rule changes with old/new values, filter by rule and date |
| Users `/users` | Admin | search, change roles |
| Login / register | everyone | forms with client checks and API errors |

How it works:

- **Types from the API.** `src/api/schema.d.ts` is generated from the OpenAPI document (`openapi-typescript`), requests go through `openapi-fetch`, so a changed DTO breaks the build, not the page. CI checks that the generated file is up to date.
- **Tokens.** The access token lives only in memory; the refresh token is an `HttpOnly` cookie set by the API, so JavaScript cannot read it. On `401` the client refreshes once and repeats the request; parallel requests share one refresh. Navigation shows only the sections of the user's roles; protected routes lead to the login page.
- **Server state** through TanStack Query: loading, error and empty states on every page; conclusions and statistics are refetched after an analysis run finishes.
- **Filters in the URL**, so a filtered view can be bookmarked or shared.
- **Two languages (Ukrainian / English)**, switch in the top bar, choice kept in `localStorage`; numbers and dates follow the language. Country and sector names are translated in the UI; texts generated by the expert system (recommendations, explanations, rule descriptions) stay Ukrainian, as in the thesis database.
- **Docker:** nginx serves the built app and proxies `/api` to the API on the same origin (no CORS), with gzip, security headers and a CSP that allows only OpenStreetMap tiles from outside.

### Run the web app locally

Requirements: Node.js 26 and a running API (Docker Compose above, or `dotnet run`).

```bash
cd web
npm ci
npm run dev        # http://localhost:5173, /api is proxied to API_URL (default http://localhost:8080)
```

Other scripts: `npm test` (Vitest + Testing Library), `npm run lint` (oxlint), `npm run build`, and `npm run api:fetch && npm run api:types` to regenerate the API types from a running API.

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

- **Web app tests** (19, Vitest + React Testing Library): login and register forms, facilities table with filters, rule edit with `409` and `400`, number formatting, language switch.

CI (GitHub Actions) builds with warnings as errors, checks that the seed schema matches the EF Core migrations and that the web API types match the OpenAPI document, and runs all tests on every push and pull request.

## Tech stack

.NET 10 (LTS), ASP.NET Core Web API, EF Core 10, Dapper, ASP.NET Core Identity + JWT, FluentValidation, Serilog, Swashbuckle, built-in rate limiting, `IMemoryCache`, `BackgroundService` + `Channel`, xUnit, Testcontainers, Docker, GitHub Actions. SQL Server 2022.

Web: React 19, TypeScript, Vite, MUI, TanStack Query, React Router, Recharts, React Leaflet, openapi-fetch + openapi-typescript, i18next, Vitest, oxlint, nginx.

Deviations from the original specification: **.NET 10 / EF Core 10** instead of .NET 8 (support of .NET 8 ended in November 2026); test assertions use xUnit `Assert` instead of FluentAssertions (version 8 has a commercial licence); **React 19** instead of React 18 (current major, required by React Leaflet 5).

## Data source and licence

Emission data: **European Environment Agency (EEA)** — *Industrial Reporting under the Industrial Emissions Directive 2010/75/EU and European Pollutant Release and Transfer Register Regulation (EC) No 166/2006*, version 10.0 (December 2023), 2007–2022.

- Dataset: https://www.eea.europa.eu/en/datahub/datahubitem-view/9405f714-8015-4b5b-a63c-280b82861b3d
- Version 10 (tabular data): https://sdi.eea.europa.eu/catalogue/srv/api/records/63a14e09-d1f5-490d-80cf-6921e4e69551?language=eng

The repository contains only a small extract (`db/seed/02_data.sql`, generated by `db/seed/generate-seed.cs`), reused with attribution; the full data is not committed. Coverage differs by country and year in version 10 (e.g. Slovakia and Czechia have no or incomplete data for recent years), which is why the demo uses Poland, Austria and Hungary. Newer versions of the dataset exist; the thesis and this project use version 10.
