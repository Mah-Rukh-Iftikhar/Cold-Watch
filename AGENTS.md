# ColdWatch Agent Instructions

ColdWatch is a cold storage monitoring and weather risk alerting platform (.NET 8, Dapper, PostgreSQL 16, DbUp and React + Vite).

## 1. Decision Ownership & ADR Log (Mandatory)

The user owns every meaningful technical decision in this repository. Follow `.agents/skills/decisions-log/SKILL.md` on every task:

* **Never decide silently:** Before choosing a library, schema design, security/RBAC rule, API pattern or infrastructure/CI configuration, present the options with honest tradeoffs of the recommended choice plus alternatives and why they would be dropped. Wait for the user's approval before implementing.
* **Document every decision:** Record every approved decision in `docs/DECISIONS.md` (next ADR number) with Context, Decision, Chosen Option Tradeoffs (in this app's context) and Alternatives Considered and Why Dropped.
* **Precedence with Ponytail:** `decisions-log` governs architectural, library, schema, security and CI choices (always ask first); once a decision is approved (or for routine implementation inside existing patterns), `ponytail` governs execution (smallest clean diff).

## 2. Required Skills (Read Before Working)

Always load the relevant skill below before writing, reviewing or refactoring code instead of guessing project conventions:

1. **Architecture, database, domain invariants & API contracts:** `.agents/skills/coldwatch/SKILL.md`
2. **Decision ownership & ADR log (`docs/DECISIONS.md`):** `.agents/skills/decisions-log/SKILL.md`
3. **Lean coding discipline:** `.agents/skills/ponytail/SKILL.md`
4. **.NET test assertions:** `.agents/skills/fluentassertions/SKILL.md`

## 3. Git, CI & Safety Rules (Always On)

1. Branch from `staging` as `<yourname>/<feature>` and open pull requests targeting `staging` (never push directly to `main`).
2. Never commit secrets (`appsettings.*.Local.json`, `.env`, `.env.local`, keys or certs).
3. Every pull request runs `.github/workflows/ci.yml` (`CI Gate`). Before pushing, verify locally:
   * Backend changes:
     ```powershell
     dotnet build backend/ColdWatch.sln
     dotnet test backend/ColdWatch.sln --no-build
     ```
   * Frontend changes (inside `frontend/` once initialized):
     ```powershell
     npm run build
     ```
4. Never commit or push changes without explaining what changed and why to the user first.

## 4. Key Documentation

1. Folder layout & ownership: `docs/FOLDER_STRUCTURE.md`
2. Data model & stock ledger: `docs/ColdWatch_Piece4_Data_Model.md`
3. Architecture specification: `docs/Piece_6_Architecture_Specification.md`
4. API, alerts & security: `docs/Piece 7 Alert Delivery, API and Security.md`
5. CI/CD & GitHub Actions: `docs/CI_CD_GITHUB_ACTIONS.md`
6. Architectural decisions log: `docs/DECISIONS.md`
