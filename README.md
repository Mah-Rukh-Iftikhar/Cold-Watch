# ColdWatch

**DI 322 Web Technologies, Project 2: Storage Management with Weather Alerts**

ColdWatch is a cold storage monitoring and environmental risk alerting platform built with **.NET 8 (C#)**, **Dapper**, **PostgreSQL 16** and **React + Vite**.

## Run the Complete App (Single Command with Docker)

### Prerequisites
* **Git**
* **Docker Desktop** (no local .NET or Node installation required)

### Start Everything
```bash
git clone https://github.com/suleman-badar/Cold-Watch.git && cd Cold-Watch && docker compose up --build
```

On Windows PowerShell:
```powershell
git clone https://github.com/suleman-badar/Cold-Watch.git; cd Cold-Watch; docker compose up --build
```

This single command builds and starts all three services:
* **Frontend UI:** http://localhost:5173
* **Backend API & Swagger:** http://localhost:5057/swagger
* **PostgreSQL 16:** `localhost:5432` (database `coldwatch_db`, user `coldwatch`, password `coldwatch_dev_pw`)

DbUp runs SQL migrations and seed data automatically when the backend starts.

To stop all services:
```bash
docker compose down
```

### Demo Mode Accounts
The Docker frontend defaults to `VITE_MOCK=true` so every screen works immediately while the remaining alert rule and auth endpoints are finished. On http://localhost:5173/login you can click any quick demo button or sign in with any password using:
* `admin` (Admin role, full access)
* `regionalmanager` (RegionalManager role)
* `operator` (Operator role)

To point the Docker frontend at the real API instead:
```bash
VITE_MOCK=false docker compose up --build
```

On Windows PowerShell:
```powershell
$env:VITE_MOCK='false'; docker compose up --build
```

## Run Locally Without Full Docker (Development Mode)

### Prerequisites
* **Git**
* **.NET 8 SDK** (`dotnet --version` should show `8.0.x`)
* **Node.js LTS** (`node --version` should show `20.x` or `22.x`)
* **Docker Desktop** (for PostgreSQL) or a local PostgreSQL 16 installation

### 1. Start PostgreSQL only
```bash
docker compose up -d postgres
```
Using a local PostgreSQL installation instead? Create a database named `coldwatch_db` and override `ConnectionStrings:DefaultConnection` in `backend/src/ColdWatch.Api/appsettings.Development.Local.json` (git ignored).

### 2. Restore, build, test and run the backend
```bash
dotnet restore backend/ColdWatch.sln
dotnet build backend/ColdWatch.sln --no-restore
dotnet test backend/ColdWatch.sln --no-build
dotnet run --project backend/src/ColdWatch.Api
```
Swagger opens at http://localhost:5057/swagger.

### 3. Install and run the frontend
In a second terminal:
```bash
cd frontend
cp .env.example .env.local
npm install
npm run dev
```
Open http://localhost:5173. To use the real backend, set `VITE_MOCK=false` in `frontend/.env.local` and restart `npm run dev`.

## Daily Git Workflow

### 1. Pull latest `staging` and create your branch
```bash
git checkout staging && git pull origin staging && git checkout -b <yourname>/<feature-name>
```
On Windows PowerShell:
```powershell
git checkout staging; git pull origin staging; git checkout -b <yourname>/<feature-name>
```

### 2. Commit and open a Pull Request
```bash
git add . && git commit -m "feat: <short description>" && git push -u origin HEAD
```
* Never push directly to `main`. Open pull requests targeting `staging`.
* Keep commits small, focused and individual.

## Repository Structure

```text
.
├── backend/            # .NET 8 four layer clean architecture solution (ColdWatch.sln)
├── frontend/           # React + Vite + Tailwind web application
├── docs/               # Specifications, work division, folder structure & diagrams
├── docker-compose.yml  # Full stack: PostgreSQL 16, .NET 8 API and React UI
├── .gitignore
└── README.md
```

* See [docs/Team_5_Member_Work_Division.md](./docs/Team_5_Member_Work_Division.md) for member ownership and planned branches.
* See [docs/FOLDER_STRUCTURE.md](./docs/FOLDER_STRUCTURE.md) for where every backend and frontend file belongs.

## Tech Stack
* **Backend:** ASP.NET Core 8 Web API, Dapper, Npgsql, DbUp, Swashbuckle (Swagger), JWT Bearer Auth
* **Database:** PostgreSQL 16 (`TIMESTAMPTZ` UTC timestamps, `NUMERIC` measurements)
* **Weather Provider:** Open-Meteo (typed `HttpClient` + `Microsoft.Extensions.Http.Resilience`)
* **Testing:** xUnit, Moq, FluentAssertions
* **Frontend:** React 18, Vite 5, Tailwind CSS 3, React Router 6, Axios
