---
name: coldwatch
description: >
  Project conventions and locked architecture rules for ColdWatch (DI-322
  Project 2: Storage Management with Weather Alerts). Use whenever writing,
  reviewing, or refactoring backend (.NET 8, Dapper, PostgreSQL, DbUp), SQL
  migrations, tests, or frontend code in this repository.
---

# ColdWatch Project Rules

Follow these locked decisions on every change. Source of truth: [docs/FOLDER_STRUCTURE.md](../../../docs/FOLDER_STRUCTURE.md) and [docs/Team_5_Member_Work_Division.md](../../../docs/Team_5_Member_Work_Division.md).

## 1. Architecture & Layer Rules (Strictly Inward)

| Project | May Reference | Must NOT Reference |
| :--- | :--- | :--- |
| `ColdWatch.Domain` | Nothing (pure C#) | Any project or NuGet package |
| `ColdWatch.Application` | `Domain` | `Infrastructure`, `Api`, Dapper, Npgsql, `HttpContext` |
| `ColdWatch.Infrastructure` | `Application`, `Domain` | `Api` |
| `ColdWatch.Api` | `Application`, `Infrastructure` | Direct SQL / Dapper in Controllers |
| `ColdWatch.UnitTests` | `Domain`, `Application` | Live PostgreSQL (mock/fake repos) |

- Register services inside your module's extension file under `Infrastructure/DependencyInjection/` — do **not** edit `Program.cs` unless changing shared app startup.
- Do **not** add NuGet packages unless needed; core packages are already installed in `*.csproj`.

## 2. Database & Dapper Rules

- **Pure PostgreSQL 16** via `Npgsql` + **Dapper** (parameterized SQL only — no EF Core, no string-interpolated SQL).
- **Timestamps:** `TIMESTAMPTZ` in UTC everywhere. Always read current time from `IClock` (never `DateTime.Now`).
- **Measurements & quantities:** `NUMERIC` in SQL, `decimal` in C# (never `float`/`double`).
- **Mapping:** `Dapper.DefaultTypeMap.MatchNamesWithUnderscores = true;` maps `snake_case` columns to `PascalCase` properties.
- **Migrations:** Embedded `.sql` scripts in `Infrastructure/Persistence/Migrations/` (`000_InitCheck.sql`, `001_InitialSchema.sql`, `002_SeedData.sql`, …) run automatically via `DbUp` on startup. Never drop or overwrite historical audit data.
- **Multi-step writes:** Use `IUnitOfWork` (active `IDbConnection` + `IDbTransaction`).

## 3. Core Domain Invariants

- **No indoor sensors:** Outdoor weather from Open-Meteo is evaluated as an environmental risk proxy against versioned `room_requirement` (`ambient_min_c` / `ambient_max_c`). Never claim outdoor temp equals indoor temp.
- **Versioned master data & rules:** Never overwrite `room_requirement` or `alert_rule` thresholds in place — insert new versions / snapshot trigger thresholds on `alert` for 3-month audits.
- **Append-only stock ledger:** Never `UPDATE`/`DELETE` `stock_movement`. Derive balance via `SUM(...)` (supporting optional `@asOf`).
  - `In`: validate product compatibility against room indoor bounds (`422` on mismatch) and room capacity.
  - `Out`: acquire `SELECT pg_advisory_xact_lock(@roomId, @productId)` inside `IUnitOfWork` and reject negative balance with `422`.
- **Weather ingestion:** Fetch **once per active city (`Location`)**, never per room. Log every attempt (success or failure) in `weather_fetch`. Treat current weather > 2h or forecast > 6h as stale.
- **Alerts & anti-storm:**
  - Partial unique index: `UNIQUE (room_id, rule_id, source_type) WHERE state IN ('Open', 'Acknowledged')` paired with `INSERT ... ON CONFLICT DO UPDATE`.
  - Keep `Forecast` and `Observation` distinct; resolve invalidated/expired forecasts with a reason.
  - Preserve `Acknowledged` state on repeat ticks; never resolve an alert just because weather data is missing or stale.
  - Alert state machine: `Open → Acknowledged`, `Open → Resolved`, `Acknowledged → Resolved`.

## 4. API & Security Contracts

- **Auth:** JWT Bearer only (`Operator`, `RegionalManager`, `Admin`). Always enforce both role **and** `user_scope` (site/region).
- **Errors:** Map exceptions via `GlobalExceptionMiddleware` to RFC 7807 `ProblemDetails` (`400`, `401`, `403`, `404`, `409`, `422`, `500`). Never leak stack traces.
- **Serialization:** Enums as strings (`JsonStringEnumConverter`). Paginated lists return `PagedResult<T>` (`items`, `page`, `pageSize`, `totalCount`).
- **Polling endpoint:** `GET /api/v1/alerts?updatedSince=<UTC-ISO-timestamp>` (default pageSize 20, max 100).

## 5. Git & Verification

- Never commit directly to `main`; branch from `staging` as `<yourname>/<feature>` and open a PR into `staging`.
- Never commit secrets (`appsettings.*.Local.json`, `.env.local`, keys/certs).
- Before pushing backend changes, run:
  ```bash
  dotnet build backend/ColdWatch.sln && dotnet test backend/ColdWatch.sln --no-build
  ```
