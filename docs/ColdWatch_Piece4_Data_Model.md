# ColdWatch, Piece 4: Data Model, Stock Ledger & Time-Zone Design

Piece 4 answers: what exactly do we store, how do we derive the facts we need from it, and how do we keep time and history honest? Every rule engine decision and every audit answer depends on this model. Below, each decision says **WHAT** the spec does and **WHY**.

## 1. The data model in one paragraph

ColdWatch stores master data (locations, rooms, versioned room requirements, products), an append-only stock ledger, immutable weather readings plus a fetch log, versioned alert rules, alerts with their acknowledgements and an append-only event trail, users/roles with optional per-user scope, and one extra table for which locations/rooms a user may see. All instants are `timestamptz` in UTC; all measurements are `numeric` mapped to C# `decimal`.

**WHY this framing:** the brief requires 10+ entities; the spec adds exactly three tables (`weather_fetch`, `alert_event`, `user_scope`) and extends two (`room_requirement` with the plant's rated outdoor range, `location` with IANA timezone and region), each for a stated reason. Nothing is added "just in case"; outage visibility, the consumer cursor and per-role visibility are what force the extras.

## 2. Entity coverage: brief entity → our table

| Brief's entity | Our table | Note / WHY |
| :--- | :--- | :--- |
| Location / City | `location` | Name, coordinates, `provider_key`, plus `iana_timezone` and `region`. The timezone lives here so conversion happens only at the edges. |
| StorageRoom | `storage_room` | Capacity with unit; status Operational / Maintenance / Offline. |
| RoomRequirement | `room_requirement` | Versioned by `effective_from`; adds `ambient_max_c` and `ambient_min_c` (the plant's rated outdoor range). |
| Product | `product` | Unit of measure and its own temperature and humidity band. |
| StockMovement | `stock_movement` | Append-only ledger. |
| WeatherReading | `weather_reading` | `applies_at`, `fetched_at`, `kind` (Observation or Forecast). |
| AlertRule | `alert_rule` | Versioned; thresholds are data. |
| Alert | `alert` | Links to the reading, the rule version and the requirement version. |
| AlertAcknowledgement | `alert_acknowledgement` | Unique per alert. |
| User and Role | `app_user`, `role` | Operator, Regional manager, Administrator. |
| *Added* | `weather_fetch` | One row per provider call, including failures; readings alone cannot show an outage. |
| *Added* | `alert_event` | Append-only history; its `id` is the consumers' cursor. |
| *Added* | `user_scope` | Which locations or rooms a user may see (a null room means the whole location). |

**WHY only three additions:** each one closes a gap the brief's entity list leaves open: outage visibility (`weather_fetch`), a stable consumer cursor and audit trail (`alert_event`), and row-level visibility for the three roles (`user_scope`).

## 3. Stock ledger: append-only, balance derived

### WHAT:
- `stock_movement` rows have `quantity > 0`, direction `In` or `Out`, and no `UPDATE` or `DELETE`.
- Current balance is a `SUM` over movements:

```sql
SELECT product_id,
       SUM(CASE direction WHEN 'In' THEN quantity ELSE -quantity END) AS on_hand
FROM stock_movement
WHERE room_id = @roomId AND occurred_at <= @asOf
GROUP BY product_id
HAVING SUM(CASE direction WHEN 'In' THEN quantity ELSE -quantity END) <> 0;
```

- The application's database role has no `UPDATE` or `DELETE` on this table; a mistake is corrected by an opposite movement with a note.
- An `Out` movement is inserted only if the resulting balance stays at or above zero, under a `pg_advisory_xact_lock` on the room and product.
- Both `occurred_at` (when it happened) and `recorded_at` (when it was entered) are stored; "stock as of" uses `occurred_at`.

### WHY:
- The brief requires an append-only ledger; deriving the balance gives full history and "stock at any past moment" for free: the same query with a different `@asOf`.
- Making it a database guarantee (no `UPDATE`/`DELETE` grant) means "current stock is derived, never edited" is enforced, not just a convention.
- The advisory lock prevents two operators removing the last pallet at the same moment from overdrawing stock.
- Storing both timestamps handles late entry on a loading dock while keeping the true entry time auditable.

## 4. Time-zone and audit design

### WHAT:
- Every instant is `timestamptz` in UTC; the IANA zone lives on `location`.
- The zone is used for exactly three things: deciding which calendar date a requirement's `effective_from` means, showing local times in API responses next to the UTC ones, and turning an inspector's "that night" into a UTC range for queries. All code gets the time from an `IClock` so tests can fix it.
- A room requirement is never edited. A change inserts a new row with a new `effective_from`; the one in force is the newest row whose date is not in the future in the room's local date.
- Weather readings are immutable; every fetch adds rows, so the same hour can hold many forecasts with different `fetched_at`.
- Each alert keeps its triggering reading, rule version, requirement version, stock snapshot and event trail.
- **Retention:** forecast rows older than 13 months are purged unless an alert references them; observations, alerts and events are kept.

### WHY:
- UTC everywhere means conversion happens only at the edges, so there is no ambiguity inside the system; the IANA zone on Location is what lets the effective-dated requirement resolve against the room's local date.
- Versioned requirements let an alert from three months ago point at the exact limits that applied when it fired, answering "why did this fire" with one query.
- Immutable readings let us reconstruct exactly what we believed on a given night (the audit question), which is why the same hour can hold several forecasts.
- The 13-month purge bounds table growth without breaking the audit trail (anything an alert references is kept).

## 5. Alert-storm and concurrency guarantees in the schema

### WHAT:

```sql
CREATE UNIQUE INDEX ux_alert_live ON alert (room_id, condition_key)
    WHERE state <> 'Resolved';
```

- The partial unique index enforces one live alert per room and condition.
- Alert rules are versioned: editing a rule inserts a new version and deactivates the old one.
- **Indexes that matter:**
  - `stock_movement (room_id, product_id, occurred_at)`
  - `weather_reading (location_id, kind, applies_at, fetched_at DESC)`
  - `alert (state, severity, raised_at)` and `alert (room_id, raised_at)`
  - `alert_event (id)` for cursor reads
  - `room_requirement (room_id, effective_from DESC)`

### WHY:
- The partial unique index makes alert-storm protection hold even if two code paths race; application logic alone could not guarantee it.
- Versioned rules mean an old alert still points at the thresholds that were true then.
- The index list is driven by the actual queries: balance-as-of, staleness check, alert filtering, and cursor reads.

## 6. Gaps and additions to flag (not in the spec yet)

- **Requirement change vs. stock already inside.** The spec does not say what happens when a new requirement version makes products already stored out of band. Proposed rule to defend: keep the room as the monitored thing, but when a new version is saved, list the stored products that no longer fit and raise a Warning. *This is a proposal, not in the spec.*
- **Explicit read/write ratio.** The spec gives counts but not a one-line ratio; the honest line is "write-heavy by row count, read-light, all appends."
- **Overdraw check and `occurred_at` ordering.** The advisory lock prevents concurrent overdraw at insert time, but back-dated movements could make a past balance negative; state whether that is allowed or validated. (The spec's risk register already notes that back-dated entries change an "as of" answer.)

## 7. Short answers for the viva

- **Why an append-only ledger?** The brief requires it, and it gives full history and stock-as-of-any-moment for free; the DB role enforces it.
- **Why store both `occurred_at` and `recorded_at`?** Late entry is normal; "stock as of" needs when it happened, audit needs when it was entered.
- **Why version requirements and rules instead of editing?** So an alert from months ago still points at the exact thresholds that applied then.
- **Why a partial unique index?** To enforce one live alert per room and condition in the database, even under races.
- **Why UTC plus IANA zone on Location?** Conversion only at the edges; local-date resolution for effective-dated requirements without ambiguity inside.
- **Why `weather_fetch` if we already store readings?** Readings cannot show an outage; the fetch log is how the staleness watchdog knows data is too old.
- **Why purge only forecasts older than 13 months?** Bounds growth while preserving anything an alert references.

## 8. Key terms explained

| Term | What it means | Why ColdWatch uses it |
| :--- | :--- | :--- |
| `timestamptz` | PostgreSQL timestamp with time zone, stored in UTC. | All instants in UTC; no ambiguity inside the system. |
| `numeric` / `decimal` | Exact decimal number type. | Measurements compared against thresholds without floating-point surprises. |
| Append-only ledger | Table where rows are only added, never edited or deleted. | Stock balance is a `SUM` over movements, like a bank statement. |
| Derived balance | Current value computed from history rather than stored. | "Current stock is derived, never edited" becomes a DB guarantee. |
| `occurred_at` / `recorded_at` | When it happened vs. when it was entered. | Late entry is normal; both are auditable. |
| `effective_from` | Date a requirement version starts applying. | Requirements are never edited; history stays intact. |
| Partial unique index | Unique index applying only to rows matching a condition. | Enforces one live alert per room and condition. |
| `pg_advisory_xact_lock` | Transaction-scoped lock in PostgreSQL. | Prevents concurrent overdraw of the last pallet. |
| Immutable readings | Rows never updated; each fetch adds new rows. | Reconstruct what we believed on a given night. |
| Snapshot (on alert) | Copy of rule/requirement/stock at fire time. | Answers "why did this fire three months ago". |
| Retention / purge | Deleting old rows by policy. | Bounds forecast growth without breaking audit. |
| Cursor (`alert_event.id`) | Monotonic id consumers use to poll new events. | Simple stateless delivery; enables the event feed. |
| `user_scope` | Per-user location/room visibility; null room = whole location. | Row-level visibility for Operator / Regional Manager / Admin. |
| ERD | Entity Relationship Diagram. | The diagram the brief requires for this piece. |
