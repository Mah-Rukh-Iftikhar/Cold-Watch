# ColdWatch — Complete Monorepo Folder Structure

*DI-322 Web Technologies — Project 2: Storage Management with Weather Alerts*

This document is the shared blueprint for where every file in the repository belongs so all 5 team members can work in parallel without merge conflicts.

---

## 1. Full Repository Layout

```text
ColdWatch/                                       # Repository root (Web-Project/)
├── .gitignore                                   # Ignores .NET, Node/Frontend, secrets & OS files
├── docker-compose.yml                           # Local PostgreSQL 16 (postgres:16-alpine) on :5432
├── README.md                                    # Clean-machine setup & quick-start guide
│
├── docs/                                        # Specifications, plans & architecture diagrams
│   ├── FOLDER_STRUCTURE.md                      
│   └── diagrams/                                # (To add) 3 required architecture diagrams
│       ├── 01-component-diagram.(png|svg|drawio)
│       ├── 02-erd.(png|svg|drawio)
│       └── 03-application-architecture.(png|svg|drawio)
│
├── backend/                                     # .NET Core 4-layer Clean Architecture solution
│   ├── README.md
│   ├── ColdWatch.sln
│   │
│   ├── src/
│   │   ├── ColdWatch.Domain/                    # Pure C# — ZERO NuGet & ZERO project references
│   │   │   ├── Entities/
│   │   │   │   ├── Location.cs                  # Aleezay
│   │   │   │   ├── StorageRoom.cs               # Aleezay
│   │   │   │   ├── RoomRequirement.cs           # Aleezay
│   │   │   │   ├── Product.cs                   # Aleezay
│   │   │   │   ├── StockMovement.cs             # Aleezay
│   │   │   │   ├── WeatherFetch.cs              # Yahya
│   │   │   │   ├── WeatherReading.cs            # Yahya
│   │   │   │   ├── AlertRule.cs                 # Rabbia
│   │   │   │   ├── Alert.cs                     # Rabbia
│   │   │   │   ├── AlertAcknowledgement.cs      # Rabbia
│   │   │   │   ├── AppUser.cs                   # Yahya
│   │   │   │   ├── Role.cs                      # Yahya
│   │   │   │   └── UserScope.cs                 # Yahya
│   │   │   ├── Enums/                           # Suleman (shared contracts)
│   │   │   │   ├── RoleType.cs
│   │   │   │   ├── RoomStatus.cs
│   │   │   │   ├── StockMovementDirection.cs
│   │   │   │   ├── WeatherReadingKind.cs
│   │   │   │   ├── AlertSeverity.cs
│   │   │   │   ├── AlertState.cs
│   │   │   │   ├── RuleMetric.cs
│   │   │   │   └── RuleOperator.cs
│   │   │   └── Exceptions/                      # Suleman (mapped to ProblemDetails)
│   │   │       ├── NotFoundException.cs         # 404
│   │   │       ├── ValidationException.cs       # 400
│   │   │       ├── DomainRuleViolationException.cs # 422
│   │   │       ├── ForbiddenScopeException.cs   # 403
│   │   │       └── ConflictException.cs         # 409
│   │   │
│   │   ├── ColdWatch.Application/               # References Domain ONLY
│   │   │   ├── Common/
│   │   │   │   ├── Interfaces/                  # Suleman (core plumbing & seam contracts)
│   │   │   │   │   ├── IDbConnectionFactory.cs
│   │   │   │   │   ├── IUnitOfWork.cs
│   │   │   │   │   ├── IClock.cs
│   │   │   │   │   └── ICurrentUserService.cs
│   │   │   │   └── Models/
│   │   │   │       └── PagedResult.cs           # Suleman (shared pagination contract)
│   │   │   ├── MasterData/                      # Aleezay
│   │   │   │   ├── Interfaces/                  # ILocationRepository, IStorageRoomRepository, IRoomRequirementRepository, IProductRepository
│   │   │   │   ├── Dtos/
│   │   │   │   └── Services/
│   │   │   ├── Stock/                           # Aleezay
│   │   │   │   ├── Interfaces/                  # IStockMovementRepository
│   │   │   │   ├── Dtos/
│   │   │   │   └── Services/                    # StockService (422 fit check, advisory lock, @asOf)
│   │   │   ├── Alerts/                          # Rabbia (engine/lifecycle) & Yahya (query/delivery)
│   │   │   │   ├── Interfaces/
│   │   │   │   │   ├── IRuleEvaluationService.cs    # Seam: Yahya calls, Rabbia implements
│   │   │   │   │   ├── IAlertLifecycleService.cs    # Seam: Yahya calls, Rabbia implements
│   │   │   │   │   ├── IAlertRuleRepository.cs
│   │   │   │   │   └── IAlertRepository.cs
│   │   │   │   ├── Dtos/
│   │   │   │   └── Services/                    # AlertRuleService, RuleEvaluationService, AlertLifecycleService
│   │   │   ├── Weather/                         # Yahya
│   │   │   │   ├── Interfaces/                  # IWeatherProviderClient, IWeatherRepository
│   │   │   │   └── Dtos/
│   │   │   └── Auth/                            # Yahya
│   │   │       ├── Interfaces/                  # IUserRepository, IJwtTokenGenerator
│   │   │       ├── Dtos/
│   │   │       └── Services/
│   │   │
│   │   ├── ColdWatch.Infrastructure/            # References Application & Domain
│   │   │   ├── DependencyInjection/             # Suleman creates 4 hooks (avoids Program.cs conflicts)
│   │   │   │   ├── CoreInfrastructureServiceExtensions.cs   # Suleman
│   │   │   │   ├── MasterDataAndStockServiceExtensions.cs   # Aleezay
│   │   │   │   ├── RuleEngineServiceExtensions.cs           # Rabbia
│   │   │   │   └── WeatherAndSecurityServiceExtensions.cs   # Yahya
│   │   │   ├── Persistence/                     # Suleman (plumbing) & Aleezay (SQL)
│   │   │   │   ├── NpgsqlConnectionFactory.cs
│   │   │   │   ├── DapperUnitOfWork.cs
│   │   │   │   ├── DatabaseMigrator.cs          # DbUp runner
│   │   │   │   └── Migrations/                  # Embedded .sql scripts run automatically on startup
│   │   │   │       ├── 000_InitCheck.sql        # Suleman
│   │   │   │       ├── 001_InitialSchema.sql    # Aleezay
│   │   │   │       └── 002_SeedData.sql         # Aleezay
│   │   │   ├── Repositories/                    # Dapper implementations only
│   │   │   │   ├── MasterData/                  # Aleezay
│   │   │   │   ├── Stock/                       # Aleezay
│   │   │   │   ├── Alerts/                      # Rabbia
│   │   │   │   ├── Weather/                     # Yahya
│   │   │   │   └── Auth/                        # Yahya
│   │   │   ├── Weather/                         # Yahya
│   │   │   │   ├── OpenMeteoClient.cs           # Typed HttpClient + Resilience pipeline
│   │   │   │   └── WeatherIngestionWorker.cs    # BackgroundService
│   │   │   ├── Auth/                            # Yahya
│   │   │   │   └── JwtTokenGenerator.cs
│   │   │   └── Time/
│   │   │       └── SystemClock.cs               # Suleman
│   │   │
│   │   └── ColdWatch.Api/                       # References Application & Infrastructure
│   │       ├── Program.cs                       # Suleman (wires all 4 DI hooks, Swagger, CORS, DbUp)
│   │       ├── appsettings.json                 # Shared config keys (ConnectionStrings, Jwt, WeatherWorker, Cors)
│   │       ├── appsettings.Development.json
│   │       ├── Middleware/
│   │       │   └── GlobalExceptionMiddleware.cs # Suleman (RFC 7807 ProblemDetails)
│   │       ├── Services/
│   │       │   └── CurrentUserService.cs        # Yahya (reads JWT claims from HttpContext)
│   │       └── Controllers/
│   │           ├── HealthController.cs          # Suleman (GET /api/v1/health)
│   │           ├── LocationsController.cs       # Aleezay
│   │           ├── RoomsController.cs           # Aleezay
│   │           ├── ProductsController.cs        # Aleezay
│   │           ├── StockController.cs           # Aleezay
│   │           ├── AlertRulesController.cs      # Rabbia
│   │           ├── AlertsController.cs          # Yahya (delegates Ack/Resolve to Rabbia)
│   │           ├── WeatherController.cs         # Yahya
│   │           ├── AuthController.cs            # Yahya
│   │           └── UsersController.cs           # Yahya
│   │
│   └── tests/
│       └── ColdWatch.UnitTests/                 # xUnit + Moq/NSubstitute + FluentAssertions
│           ├── SanityTests.cs                   # Suleman (starter test)
│           └── Alerts/                          # Rabbia (Rule Engine T01–T14 unit tests)
│
└── frontend/                                    # Mahrukh — SPA (React + Vite recommended)
    ├── README.md
    ├── package.json
    ├── vite.config.ts
    ├── .env.example                             # Template for VITE_API_BASE_URL (commit this, not .env.local)
    └── src/
        ├── api/                                 # Axios client, JWT interceptor, endpoint wrappers
        ├── context/                             # AuthContext (token, decoded role, logout)
        ├── components/                          # Shared UI (Layout, Navbar, Loading/Empty/Error, Modals)
        ├── pages/
        │   ├── LoginPage.tsx                    # /login
        │   ├── DashboardPage.tsx                # / (KPIs, weather status, stale badge, poll-now)
        │   ├── RoomsPage.tsx                    # /rooms (locations, rooms, requirement versions)
        │   ├── StockPage.tsx                    # /stock (products, derived balances, asOf, IN/OUT)
        │   ├── AlertsPage.tsx                   # /alerts (filters, 30s polling, ack/resolve, audit drawer)
        │   └── AdminPage.tsx                    # /admin (alert rules & users — Admin only)
        ├── App.tsx                              # Routes & role guards
        └── main.tsx
```

---

## 2. Backend Layer Dependency Rules (Strictly Inward)

| Project | May Reference | Must NOT Reference |
| :--- | :--- | :--- |
| `ColdWatch.Domain` | *(nothing — pure C#)* | Application, Infrastructure, Api, or any NuGet package |
| `ColdWatch.Application` | `ColdWatch.Domain` | Infrastructure, Api, Dapper, Npgsql, ASP.NET Core `HttpContext` |
| `ColdWatch.Infrastructure` | `ColdWatch.Application`, `ColdWatch.Domain` | `ColdWatch.Api` |
| `ColdWatch.Api` | `ColdWatch.Application`, `ColdWatch.Infrastructure` | Direct SQL / Dapper calls inside Controllers |
| `ColdWatch.UnitTests` | `ColdWatch.Domain`, `ColdWatch.Application` | Live PostgreSQL (use mocks/fakes for unit tests) |

---

## 3. Who Owns Which Folder (Quick Lookup)

| Member | Primary Folders |
| :--- | :--- |
| **Suleman** | `backend/ColdWatch.sln`, `Domain/Enums`, `Domain/Exceptions`, `Application/Common`, `Infrastructure/DependencyInjection/CoreInfrastructure*`, `Infrastructure/Persistence/{Npgsql*,Dapper*,DatabaseMigrator.cs}`, `Api/Program.cs`, `Api/Middleware`, `docs/diagrams/` |
| **Aleezay** | `Infrastructure/Persistence/Migrations/001–002*.sql`, `Application/{MasterData,Stock}`, `Infrastructure/Repositories/{MasterData,Stock}`, `Api/Controllers/{Locations,Rooms,Products,Stock}Controller.cs` |
| **Rabbia** | `Application/Alerts` (rules, engine, lifecycle), `Infrastructure/Repositories/Alerts`, `Api/Controllers/AlertRulesController.cs`, `tests/ColdWatch.UnitTests/Alerts` |
| **Yahya** | `Application/{Weather,Auth}`, `Infrastructure/{Weather,Auth}`, `Infrastructure/Repositories/{Weather,Auth}`, `Api/Services/CurrentUserService.cs`, `Api/Controllers/{Auth,Users,Weather,Alerts}Controller.cs` |
| **Mahrukh** | `frontend/` |
