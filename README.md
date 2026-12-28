# ColdWatch

**DI-322 Web Technologies — Project 2: Storage Management with Weather Alerts**

ColdWatch is a cold-storage monitoring and environmental-risk alerting platform built with **.NET Core (C#)**, **Dapper**, and **PostgreSQL**, paired with a web frontend.

---

## Repository Structure

```text
.
├── backend/            # .NET Core 4-layer clean architecture solution (ColdWatch.sln)
├── frontend/           # Web UI (React + Vite or Angular)
├── docs/               # Final specification & architecture diagrams (Component, ERD, Layering)
├── docker-compose.yml  # Local PostgreSQL 16 container
├── .gitignore
└── README.md
```

---

## Tech Stack

- **Backend:** ASP.NET Core Web API, Dapper, Npgsql, DbUp, Swashbuckle (Swagger), JWT Bearer Auth
- **Database:** PostgreSQL 16 (`TIMESTAMPTZ` UTC timestamps, `NUMERIC` measurements)
- **Weather Provider:** Open-Meteo (via typed `HttpClient` + `Microsoft.Extensions.Http.Resilience`)
- **Frontend:** Single-Page Web Application inside `/frontend`

---

## Team & Branching Workflow

1. Create a feature branch off `main` (e.g., `<name>/<feature>`).
2. Open a Pull Request into `main` (direct pushes and force pushes to `main` are blocked).
3. Keep commits small, focused, and individual.

See [Team_5_Member_Work_Division.md](./Team_5_Member_Work_Division.md) for module ownership and planned branches.

---

## Local Setup

> Detailed build, migration, and run commands will be expanded as Steps 2–8 are completed.

1. Start PostgreSQL:
   ```bash
   docker compose up -d
   ```
2. Run the backend API inside `/backend` (once the `.NET` solution is initialized in Step 2).
3. Run the frontend inside `/frontend` (once the web app is initialized).
