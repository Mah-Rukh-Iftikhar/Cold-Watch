# Master data, requirements and stock ledger (Aleezay, Pieces 1 and 4)

## Where things are
| Area | Files |
|---|---|
| Schema and seed | `backend/src/ColdWatch.Infrastructure/Persistence/Migrations/001_InitialSchema.sql`, `002_SeedData.sql` |
| Domain entities | `ColdWatch.Domain/Entities/` (Location, StorageRoom, RoomRequirement, Product, StockMovement) |
| Application | `ColdWatch.Application/MasterData/` and `Stock/` (Interfaces, Dtos, Services) |
| Dapper repositories | `ColdWatch.Infrastructure/Repositories/MasterData/` and `Stock/` |
| DI hook | `ColdWatch.Infrastructure/DependencyInjection/MasterDataAndStockServiceExtensions.cs` |
| Controllers | `LocationsController`, `RoomsController`, `ProductsController`, `StockController` |

## Endpoints
`GET/POST/PUT /api/v1/locations|rooms|products` (writes: Admin) |
`GET/POST /api/v1/rooms/{id}/requirements` (POST: RegionalManager, Admin; no PUT/DELETE: versions are append only) |
`POST /api/v1/stock-movements` (Operator, RegionalManager, Admin) | `GET /api/v1/rooms/{id}/stock?asOf=&page=&pageSize=` (returns `PagedResult<StockMovement>`, page size clamped to 1..200) |
All location, room and stock endpoints enforce `user_scope` (`locationId` and `roomId` claims; Admin bypasses scope). Missing or invalid JWT user ids return 401.

## Design decisions (for the viva)
* Stock is never stored: balance = SUM of movements; `asOf` gives any past moment. `stock_movement` is append only (database trigger blocks UPDATE and DELETE).
* Stock in is rejected with 422 when the room's temperature/humidity band is not INSIDE the product's band.
* `pg_advisory_xact_lock(room, product)` inside one transaction stops two clerks removing the same last stock (see `backend/tests/sql/concurrency_test.sh`: without the lock the balance goes to -60, with it stays 20).
* Stock in also acquires a room level lock `pg_advisory_xact_lock(room, 0)` before summing room total so concurrent deliveries of different products cannot exceed room capacity.
* A back dated `Out` is checked against the running balance at every later point, not just now.
* Requirement versions are new rows with `effective_from` (a LOCAL date at the room's location). A new version returns `Warnings` for stored products that no longer fit (warn, do not block) after inserting so duplicate dates return 409 immediately.
* Extra rules added: stock in only into an Operational room; `OccurredAt` cannot be in the future; a requirement cannot start in the past; duplicate names on `UPDATE` return 409.
* Capacity check rejects `In` movements with 422 when `product.Unit` does not match `room.CapacityUnit`.

## Tests
`backend/tests/sql/stock_and_schema_tests.sql` (11 checks) and `concurrency_test.sh`, run against PostgreSQL 16:
```
psql -h localhost -U postgres -d coldwatch_db -f backend/tests/sql/stock_and_schema_tests.sql
```
The SQL test file rolls back, so it is safe to run on a seeded database. Do not run `concurrency_test.sh` against a shared or seeded database because it inserts permanent `product` and `stock_movement` rows.
Unit tests for `MasterDataService` and `StockService` live in `backend/tests/ColdWatch.UnitTests/MasterData/` and `backend/tests/ColdWatch.UnitTests/Stock/`.
