# ColdWatch Continuous Integration (GitHub Actions)

This document explains how GitHub Actions is configured in ColdWatch, how the single `ci.yml` + `CI Gate` pattern works under the hood and how to explain this setup clearly during your project viva.

## 1. What GitHub Actions CI Is

**Continuous Integration (CI)** means that every time a teammate pushes code or opens a pull request, an automated server downloads the code, builds it and runs tests in a clean environment before anyone merges it.

**GitHub Actions** is GitHub's built in automation platform. It reads YAML workflow files inside `.github/workflows/`. Whenever a matching Git event happens (such as opening a pull request into `staging` or `main`), GitHub spins up fresh temporary Linux virtual machines (`ubuntu-latest`), runs the jobs defined in the workflow and reports a green check or red failure directly on the pull request.

## 2. Our Single Workflow + `CI Gate` Architecture (`.github/workflows/ci.yml`)

ColdWatch uses **one unified workflow** (`.github/workflows/ci.yml`) with **5 jobs** so that **every pull request** (backend, database, frontend or docs) produces one mandatory status check called **`CI Gate`**, while still skipping irrelevant heavy jobs:

1. **`changes` (Detect Changed Areas)**
   * Runs first on every push or pull request to `staging` or `main`.
   * Uses native `git diff --name-only` (zero third party actions) to inspect which folders changed and outputs three flags: `backend`, `db` and `frontend`.
   * If `.github/workflows/ci.yml` itself changes or the workflow is triggered manually (`workflow_dispatch`), all three flags are set to `true`.

2. **`backend` (Backend Build & Unit Tests)**
   * Runs only when `backend/**` changed (`if: needs.changes.outputs.backend == 'true'`).
   * Uses `actions/checkout@v7` and `actions/setup-dotnet@v6` (Node 24 native, with NuGet caching).
   * Runs `dotnet restore`, `dotnet build --no-restore --configuration Release` and `dotnet test --no-build --configuration Release`.

3. **`db` (Database Migrations & SQL Tests)**
   * Runs only when `backend/src/ColdWatch.Infrastructure/Persistence/**`, `backend/tests/sql/**` or `backend/src/ColdWatch.Api/Program.cs` changed.
   * Starts a temporary **`postgres:16-alpine` Docker service container** with a `pg_isready` health check.
   * Boots `ColdWatch.Api` so **DbUp** runs `000_InitCheck.sql`, `001_InitialSchema.sql` and `002_SeedData.sql` on a fresh database, verifies `GET /api/v1/health`, inspects `schemaversions` and runs `backend/tests/sql/stock_and_schema_tests.sql` (`T1` to `T11`).

4. **`frontend` (Frontend Install & Build)**
   * Runs only when `frontend/**` changed.
   * Checks whether `frontend/package.json` exists yet, installs Node.js 22 LTS (`actions/setup-node@v7`), runs `npm ci` and runs `npm run build`.

5. **`ci-gate` (`CI Gate`)**
   * Always runs (`if: always()`) after `changes`, `backend`, `db` and `frontend` complete.
   * Passes if every job ended in `success` or `skipped`; fails if any triggered job ended in `failure` or `cancelled`.
   * This is the **single required status check** you enforce in GitHub Branch Protection so every PR is strictly gated without skipped jobs ever hanging in "Waiting".

## 3. Professional Best Practices Built In

1. **Single mandatory `CI Gate` check:** Compatible with GitHub Branch Protection across all PR types (docs, frontend, backend or SQL).
2. **Native `git diff` path detection (no third party actions):** Avoids supply chain risk and third party Node runtime deprecation issues.
3. **Node 24 native official actions (`checkout@v7`, `setup-dotnet@v6`, `setup-node@v7`):** Zero deprecation warnings on modern GitHub runners.
4. **Least privilege (`permissions: contents: read`):** Restricts `GITHUB_TOKEN` to read only access.
5. **Concurrency (`cancel-in-progress: true`):** Automatically cancels outdated runs when a teammate pushes another commit to the same PR.
6. **Timeouts (`timeout-minutes: 5` or `10`):** Prevents hung processes from burning runner minutes.
7. **Manual trigger (`workflow_dispatch:`):** Lets any maintainer run the entire suite from the GitHub **Actions** tab on demand.

## 4. How to Make `CI Gate` Mandatory on GitHub

1. Open your repository on GitHub and go to **Settings > Branches** (or **Settings > Rules > Rulesets**).
2. Add a rule targeting `staging` (and another for `main`).
3. Enable **Require a pull request before merging** (1 approval).
4. Enable **Require status checks to pass before merging**, search for **`CI Gate`** and select it.
5. Save the rule. From that point on, GitHub physically disables the **Merge** button until `CI Gate` is green.

## 5. Real Advantages Already Proven in ColdWatch

1. **Catches SQL syntax and DbUp integration errors automatically:**
   In PR #16, running migrations through the real `ColdWatch.Api` startup caught both an index placed inside `CREATE TABLE` and DbUp's variable preprocessor choking on BCrypt `$2b$` hashes.
2. **Protects a 5 person team from breaking each other:**
   Every teammate gets automated build and test feedback within ~30 to 60 seconds of pushing.
3. **Zero hosting cost:**
   Public repositories get free unlimited GitHub Actions minutes.

## 6. Viva Quick Reference (Questions & Short Answers)

1. **Why use a `CI Gate` job instead of making `backend`, `db` and `frontend` all required checks?**
   Because path filtered jobs are skipped when their files did not change. If a skipped job is marked required in GitHub Branch Protection, the PR stays stuck in "Waiting" forever. `CI Gate` always runs, accepts `skipped` jobs and fails if any triggered job failed.
2. **Why does the `db` job boot `ColdWatch.Api` instead of only running `psql` on `.sql` files?**
   Running `psql` alone only checks raw SQL. Booting `ColdWatch.Api` tests embedded resource packaging and the real **DbUp** migration runner (which caught the BCrypt `$2b$` bug).
3. **Why did you use `git diff` instead of a third party path filter action?**
   Fewer third party dependencies reduces supply chain risk and avoids runtime deprecation warnings.
4. **Why set `permissions: contents: read`?**
   Principle of least privilege: CI only needs read access to build and test code, never write access to the repo.
5. **Why use `concurrency` with `cancel-in-progress: true`?**
   Pushing a quick fix to a PR immediately cancels the obsolete run so feedback arrives faster.
6. **Why integrate into `staging` with CI before merging into `main`?**
   All 5 team members merge reviewed, CI verified PRs into `staging`, keeping `main` clean and demo ready until final end to end testing.
