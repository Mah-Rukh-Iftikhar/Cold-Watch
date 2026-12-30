# ColdWatch

**DI-322 Web Technologies — Project 2: Storage Management with Weather Alerts**

ColdWatch is a cold-storage monitoring and environmental-risk alerting platform built with **.NET 8 (C#)**, **Dapper**, and **PostgreSQL 16**, paired with a web frontend.

---

## Quick Start for Team Members (One Command)

### Prerequisites
- **Git**
- **.NET 8 SDK** (`dotnet --version` should show `8.0.x`)
- **Docker Desktop** *(recommended — runs PostgreSQL 16 automatically)*, or a local PostgreSQL 16 installation
- **Node.js (LTS)** *(needed for `/frontend`)*

### First-Time Setup: Clone, Start DB, Restore, Build & Test

**Git Bash / macOS / Linux:**
```bash
git clone https://github.com/suleman-badar/Cold-Watch.git && cd Cold-Watch && docker compose up -d && dotnet restore backend/ColdWatch.sln && dotnet build backend/ColdWatch.sln --no-restore && dotnet test backend/ColdWatch.sln --no-build
```

**Windows PowerShell:**
```powershell
git clone https://github.com/suleman-badar/Cold-Watch.git; cd Cold-Watch; docker compose up -d; dotnet restore backend/ColdWatch.sln; dotnet build backend/ColdWatch.sln --no-restore; dotnet test backend/ColdWatch.sln --no-build
```

To run the API locally (Swagger opens at `/swagger` in Development):
```bash
dotnet run --project backend/src/ColdWatch.Api
```

> **Using local PostgreSQL instead of Docker?** Skip `docker compose up -d` and create a database named `coldwatch_db`, then override the connection string in `backend/src/ColdWatch.Api/appsettings.Development.Local.json` (git-ignored) so you never commit your personal password.

---

## Daily Workflow (Start Working on a Feature)

### 1. Pull latest `staging` & create your branch
**Git Bash / macOS / Linux:**
```bash
git checkout staging && git pull origin staging && git checkout -b <yourname>/<feature-name>
```

**Windows PowerShell:**
```powershell
git checkout staging; git pull origin staging; git checkout -b <yourname>/<feature-name>
```

### 2. Sync your existing branch with latest `staging`
```bash
git fetch origin && git merge origin/staging && dotnet restore backend/ColdWatch.sln && dotnet build backend/ColdWatch.sln --no-restore
```

### 3. Commit & open a Pull Request
```bash
git add . && git commit -m "feat: <short description>" && git push -u origin HEAD
```
* Never push directly to `main`. Open a Pull Request into `staging`.
* Keep commits small, focused and individual.

---

## Repository Structure

```text
.
├── backend/            # .NET 8 4-layer clean architecture solution (ColdWatch.sln)
├── frontend/           # Web UI (React + Vite or Angular)
├── docs/               # Specifications, work division, folder structure & diagrams
├── docker-compose.yml  # Local PostgreSQL 16 container (port 5432)
├── .gitignore
└── README.md
```

- See [docs/Team_5_Member_Work_Division.md](./docs/Team_5_Member_Work_Division.md) for member ownership and planned branches.
- See [docs/FOLDER_STRUCTURE.md](./docs/FOLDER_STRUCTURE.md) for where every backend and frontend file belongs.

---

## Tech Stack

- **Backend:** ASP.NET Core 8 Web API, Dapper, Npgsql, DbUp, Swashbuckle (Swagger), JWT Bearer Auth
- **Database:** PostgreSQL 16 (`TIMESTAMPTZ` UTC timestamps, `NUMERIC` measurements)
- **Weather Provider:** Open-Meteo (typed `HttpClient` + `Microsoft.Extensions.Http.Resilience`)
- **Testing:** xUnit, Moq, FluentAssertions
- **Frontend:** Single-Page Web Application inside `/frontend`
