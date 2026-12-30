# ColdWatch Architectural Decision Records (ADRs)

This log records every meaningful technical, schema, security and infrastructure decision approved by the project owner, along with its tradeoffs in ColdWatch and why alternatives were dropped.

## ADR 01: Use a `staging` Integration Branch Before Final Merge to `main`

* **Status:** Accepted
* **Decision:** Create a `staging` branch from `main`, retarget all feature pull requests to `staging` and merge `staging` into `main` only after end to end integration testing.
* **Why in this app:** Five team members are building interdependent modules (database schema, master data, rule engine, auth/weather and frontend) in parallel. Integrating into `staging` keeps `main` stable and demo ready while modules are still landing piecemeal.
* **Tradeoffs of `staging` in this app:**
  * Every teammate must branch from and target `staging` instead of `main`, which adds one extra branch to keep straight.
  * Delays merging into `main` until final integration, so `staging` must be kept continuously green.
* **Alternatives Considered and Why Dropped:**
  * **Trunk Based Development (merge directly to `main`):** Simpler for beginners, dropped because incomplete modules landing separately could leave `main` half integrated before the final demo.

## ADR 02: Dual Identifier Pattern on `app_user` (`INT id` + `UUID public_id`)

* **Status:** Accepted
* **Decision:** Keep `id INT GENERATED ALWAYS AS IDENTITY` as the internal primary key and foreign key target on `app_user`, and add `public_id UUID NOT NULL DEFAULT gen_random_uuid() UNIQUE` for external API exposure.
* **Why in this app:** Existing C# seam interfaces (`ICurrentUserService.UserId`, `IAlertLifecycleService`) and internal foreign keys already use `int`, while exposing sequential integer user IDs externally leaks user count and invites enumeration.
* **Tradeoffs of Dual IDs in this app:**
  * Adds one extra 16 byte column and unique index on `app_user`, and requires mapping between `public_id` at API edges and `id` internally.
* **Alternatives Considered and Why Dropped:**
  * **Sequential `INT` everywhere:** Leaks user count and allows guessing user IDs in API URLs.
  * **Replace `app_user.id` with `UUID` primary key:** Would break existing merged C# seam interfaces (`ICurrentUserService`, `IAlertLifecycleService`) and require cascading schema changes across all referencing tables.

## ADR 03: Disable DbUp Variable Substitution Globally

* **Status:** Accepted
* **Decision:** Add `.WithVariablesDisabled()` in `DatabaseMigrator.cs`.
* **Why in this app:** DbUp enables `$variable$` preprocessing by default, which crashed startup on `002_SeedData.sql` (`Variable 2b has no value defined`) when reading BCrypt password hashes starting with `$2b$11$...`, and conflicts with PostgreSQL dollar quoted functions (`$$`).
* **Tradeoffs of Disabling DbUp Variables in this app:**
  * SQL migration scripts cannot use DbUp `$token$` string substitution if we ever wanted dynamic SQL templating.
* **Alternatives Considered and Why Dropped:**
  * **Escape `$` inside seed SQL scripts:** Fragile and easy for teammates to forget whenever adding new seeded users or PL/pgSQL triggers.

## ADR 04: Single Unified `.github/workflows/ci.yml` With Native `git diff` Path Detection and Mandatory `CI Gate`

* **Status:** Accepted
* **Decision:** Consolidate backend, database migration and frontend checks into one `.github/workflows/ci.yml` that detects changed folders with native `git diff`, runs only affected jobs and finishes with an always run `CI Gate` job.
* **Why in this app:** Allows marking one single check (`CI Gate`) as mandatory in GitHub Branch Protection across all PR types (backend, SQL, frontend or docs) without skipped path filtered jobs hanging in "Waiting", while using zero third party actions and Node 24 native official actions (`checkout@v7`, `setup-dotnet@v6`, `setup-node@v7`).
* **Tradeoffs of Unified `ci.yml` + `CI Gate` in this app:**
  * One larger YAML file (~200 lines) instead of three smaller workflow files, and `changes` adds ~10 seconds of `git diff` overhead before jobs start.
* **Alternatives Considered and Why Dropped:**
  * **Three separate path filtered workflow files:** Simpler per file, dropped because GitHub Branch Protection permanently blocks PRs whenever a required path filtered workflow is skipped.
  * **Third party `dorny/paths-filter` action:** Adds external supply chain dependency and Node runtime deprecation risk when 20 lines of native `git diff` do the same job.
