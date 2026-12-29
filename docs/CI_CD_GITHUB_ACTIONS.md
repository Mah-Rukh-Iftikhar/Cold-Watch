# ColdWatch Continuous Integration (GitHub Actions)

This document explains how GitHub Actions is configured in ColdWatch, what happens under the hood on every pull request and how to explain this setup clearly during your project viva.

## 1. What GitHub Actions CI Is

**Continuous Integration (CI)** means that every time a teammate pushes code or opens a pull request, an automated server downloads the code, builds it and runs tests in a clean environment before anyone merges it.

**GitHub Actions** is GitHub's built in automation platform. It reads YAML workflow files inside `.github/workflows/`. Whenever a matching Git event happens (such as opening a pull request into `staging`), GitHub spins up a fresh temporary Linux virtual machine (`ubuntu-latest`), runs the steps defined in the workflow and reports a green check or red failure directly on the pull request.

## 2. Our Three Workflows

ColdWatch uses three separate, path filtered workflows inside `.github/workflows/`:

1. **`backend-ci.yml` (Backend CI)**
   * **Triggers when:** files under `backend/**` change on a push or pull request targeting `staging` or `main` (or when triggered manually).
   * **What it runs:**
     1. Checks out the repository (`actions/checkout@v4`).
     2. Installs the .NET 8 SDK (`actions/setup-dotnet@v4`) with NuGet caching enabled.
     3. Runs `dotnet restore backend/ColdWatch.sln`.
     4. Runs `dotnet build backend/ColdWatch.sln --no-restore --configuration Release`.
     5. Runs `dotnet test backend/ColdWatch.sln --no-build --configuration Release`.

2. **`db-ci.yml` (Database & Migration CI)**
   * **Triggers when:** files under `backend/src/ColdWatch.Infrastructure/Persistence/**`, `backend/tests/sql/**` or `backend/src/ColdWatch.Api/Program.cs` change.
   * **What it runs:**
     1. Starts a real temporary **`postgres:16-alpine` Docker service container** alongside the runner and waits until `pg_isready` reports healthy.
     2. Builds `ColdWatch.Api` (which embeds `000_InitCheck.sql`, `001_InitialSchema.sql` and `002_SeedData.sql`).
     3. Boots `ColdWatch.Api`, forcing **DbUp** to run every migration on a blank database, then polls `GET /api/v1/health` to confirm the API connects to PostgreSQL.
     4. Queries `schemaversions` and executes `backend/tests/sql/stock_and_schema_tests.sql` (`T1` to `T11`) with `ON_ERROR_STOP=1`.

3. **`frontend-ci.yml` (Frontend CI)**
   * **Triggers when:** files under `frontend/**` change.
   * **What it runs:**
     1. Checks whether `frontend/package.json` exists yet (so docs only edits in `frontend/` do not fail before the SPA is merged).
     2. Installs Node.js 20 LTS, runs `npm ci` (clean reproducible install from `package-lock.json`) and runs `npm run build` to verify the Vite production bundle compiles with zero errors.

## 3. Professional Best Practices Built Into These Workflows

1. **Path filtering (`paths:`):**
   Each workflow only runs when relevant files change. A frontend pull request does not waste time spinning up PostgreSQL, and a SQL migration change always runs the full database suite.
2. **Least privilege permissions (`permissions: contents: read`):**
   Every workflow restricts `GITHUB_TOKEN` to read only repository access. Even if a third party dependency were compromised during build, it cannot push code, approve pull requests or modify releases.
3. **Concurrency control (`concurrency:` with `cancel-in-progress: true`):**
   If a teammate pushes a second commit while the first CI run is still running on the same branch, GitHub automatically cancels the outdated run so feedback stays fast.
4. **Job timeouts (`timeout-minutes: 10`):**
   Prevents a hung test or stuck server process from tying up a runner indefinitely (GitHub's default timeout is 6 hours).
5. **Dependency caching (`cache: true`):**
   Caches NuGet packages across runs using `*.csproj` hashes so subsequent builds finish much faster.
6. **Manual trigger (`workflow_dispatch:`):**
   Allows any maintainer to run any workflow manually from the **Actions** tab on GitHub without pushing an empty commit.
7. **Clean ephemeral environment (`ubuntu-latest` + `postgres:16-alpine`):**
   Eliminates "it works on my machine" bugs because every pull request is verified on a fresh machine with a brand new empty database.

## 4. What Happens Under the Hood (Step by Step)

When a teammate opens a pull request into `staging`:
1. GitHub compares the changed file paths in the pull request against each workflow's `paths:` list.
2. For each matching workflow, GitHub provisions a brand new virtual machine (`ubuntu-latest`).
3. If the workflow declares `services: postgres:`, GitHub pulls `postgres:16-alpine`, starts it on `localhost:5432` and waits for its Docker health check (`pg_isready`) to pass before starting step 1.
4. Each `step` executes sequentially. If any command exits with a nonzero exit code, the job stops immediately, marks the check red on the pull request and preserves the full console log.
5. When the job finishes, GitHub destroys both the virtual machine and the temporary PostgreSQL container so nothing leaks between runs.

## 5. Real Advantages Already Proven in ColdWatch

1. **Catches SQL syntax and DbUp integration errors automatically:**
   In PR #16, running `001_InitialSchema.sql` and `002_SeedData.sql` through the real `ColdWatch.Api` startup caught two issues that manual reading can miss: an index statement placed inside `CREATE TABLE` and DbUp's variable preprocessor choking on BCrypt `$2b$` hashes. `db-ci.yml` prevents that class of bug from ever reaching `staging`.
2. **Protects a 5 person team from breaking each other:**
   Every teammate gets automated build and test feedback within ~30 to 60 seconds of pushing, before the maintainer even starts reviewing.
3. **Zero hosting cost:**
   GitHub provides free unlimited Actions minutes for public repositories.

## 6. How to Use It Day to Day

1. **Check PR status:** Scroll to the bottom of any pull request on GitHub and look at the **Checks** box. Click **Details** on any failed check to inspect the exact failing step and compiler or SQL error.
2. **Run a workflow manually:** Open the **Actions** tab in the GitHub repository, pick a workflow on the left (for example **Database & Migration CI**), click **Run workflow**, choose `staging` and click the green button.
3. **Note on branch protection:** If you later turn on **Require status checks to pass before merging**, remember that a `paths:` filtered workflow does not run on PRs that do not touch its paths, so only mark checks that run on every PR as required.

## 7. Viva Quick Reference (Questions & Short Answers)

1. **Why did you use three separate workflows with `paths:` instead of one big workflow?**
   So frontend PRs do not waste time spinning up .NET and PostgreSQL, while backend and database PRs run only the checks that matter to their changed files.
2. **Why does `db-ci.yml` boot `ColdWatch.Api` instead of only running `psql` on `.sql` files?**
   Running `psql` alone only tests raw SQL. Booting `ColdWatch.Api` tests the real embedded resource packaging and **DbUp** migration runner (which is what actually caught the BCrypt `$2b$` variable substitution bug).
3. **Why did you set `permissions: contents: read`?**
   Principle of least privilege: CI only needs to read code to build and test it, never write to the repository.
4. **Why use `concurrency` with `cancel-in-progress: true`?**
   When someone pushes multiple commits quickly to a PR, canceling stale runs saves runner time and gives faster feedback on the latest commit.
5. **What is the difference between `npm ci` and `npm install` in CI?**
   `npm ci` installs the exact dependency versions locked in `package-lock.json` and fails if the lockfile is out of sync, guaranteeing reproducible builds.
6. **Why use a `staging` branch with CI before merging into `main`?**
   All 5 team members integrate their modules into `staging` where CI verifies each PR continuously, keeping `main` clean and demo ready until final end to end verification.
