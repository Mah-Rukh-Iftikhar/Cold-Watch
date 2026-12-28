# ColdWatch, Piece 2: Database Paradigm and Engine Selection

*DI-322 Web Technologies — Project 2: Storage Management with Weather Alerts*

Piece 2 answers one foundational architectural question: **what shapes of data exist in our system, which database paradigm fits them best under our constraints, and why did we choose Pure PostgreSQL over NoSQL, Time-Series, Ledger, Polyglot, TimescaleDB, and SQL Server alternatives?** Below, every decision states **WHAT** we decided and **WHY**, backed by workload math and database mechanics so it can be defended clearly in the viva.

---

## 1. Our Database Decision in One Paragraph

**WHAT we chose:** ColdWatch uses **Pure PostgreSQL** as its single, unified database engine, accessed exclusively through **`Npgsql` and `Dapper`** using parameterized plain SQL, with **`TIMESTAMPTZ` (UTC)** for all instants and **`NUMERIC` (`decimal`)** for all measurements and quantities.

**WHY this choice wins:** Choosing a database starts with data structures and access patterns, not brand names. Project 2 combines **four different data structures** inside one system—relational master data, an append-only ACID stock ledger, an append-heavy weather time-series stream, and a stateful alert lifecycle permanently cross-linked to weather readings for 3-month audits—while enforcing two non-negotiable rules from the brief:
1. **All data access must go through Dapper** (which requires an ADO.NET SQL `IDbConnection`).
2. **Clean-machine runnable** (a stranger must be able to clone the repository and spin up the database cleanly from the `README`).

Pure PostgreSQL handles all four data shapes inside **one ACID engine** with database-level guarantees (partial unique indexes against alert storms, transaction-scoped advisory locks against negative stock, and `TIMESTAMPTZ` UTC enforcement), zero extension fragility on a clean machine, and a zero-code-change upgrade path to TimescaleDB if scale ever grows 100×.

---

## 2. The 4 Data Structures Inside Our System

Before comparing database engines, we broke Project 2’s 10+ required entities down into their actual runtime **data shapes and mutation patterns**:

### A. Relational Master & Security Data *(Small volume, low writes, heavy multi-table joins)*
- **Entities:** `Location / City`, `StorageRoom`, `RoomRequirement` (effective-dated versions), `Product`, `AlertRule`, `User`, `Role` (and role/location scope).
- **Behavior:** Hundreds to a few thousand rows total. Rarely modified, but joined constantly during rule evaluation and API queries (e.g., *"Find every operational room in Lahore, its currently effective temperature/humidity requirements, and the products stored inside it"*).
- **What it demands:** Strict Foreign Keys, `CHECK` constraints (`min_temp < max_temp`), unique constraints, and fast relational `JOIN`s.

### B. Append-Only Transactional Ledger *(Medium volume, zero overwrites, strict concurrency)*
- **Entities:** `StockMovement` (`IN` or `OUT`, quantity, product, room, timestamp, recorded by user).
- **Behavior:** The brief mandates: *"Current stock is derived from movements, never edited directly."* Like a bank ledger, rows are **only inserted, never updated or deleted**, and balances (now or at any historical `@asOf` timestamp) are derived via `SUM(...)`.
- **What it demands:** Strict **ACID transactions and concurrency locking**. If 50 crates remain in a room and two operators simultaneously submit `OUT 40`, the database must serialize those checks so stock never drops to `-30`, and `IN` movements never exceed `StorageRoom.Capacity`.

### C. Time-Series Telemetry Stream *(Fastest-growing table, periodic batch appends, time-window reads)*
- **Entities:** `WeatherReading` (location, `applies_to` time, `fetched_at` time, temperature, humidity, `Observation` vs. `Forecast`) plus fetch logs.
- **Real Workload & Scale Math:**
  - **Baseline (200 rooms across ~25 cities, hourly fetch, 1 observation + 48 forecast hours):**
    $$25 \text{ cities} \times 24 \text{ polls/day} \times 49 \text{ rows} = 29,400 \text{ rows/day} \approx 10.7 \text{ million rows/year}$$
  - **Aggressive Stress Case (200 rooms across 40 cities, 15-minute fetch, 1 observation + 24 forecast hours):**
    $$40 \text{ cities} \times 96 \text{ polls/day} \times 25 \text{ rows} = 96,000 \text{ rows/day} \approx 35.0 \text{ million rows/year}$$
- **What it demands:** Fast batched inserts, compact time-ordered indexing (`(location_id, applies_at DESC)` and BRIN indexes), and safe retention that never breaks historical alert audits.

### D. Stateful Incident Lifecycle & Audit Graph *(In-place state transitions + permanent cross-links)*
- **Entities:** `Alert` (`Open → Acknowledged → Resolved`) and `AlertAcknowledgement` (append-only who/when/note).
- **Behavior:** `Alert` rows transition state in place, are queried across 5 filter dimensions (`room`, `location`, `severity`, `state`, `date`), must **physically block duplicate active alerts** during multi-day heatwaves (**Alert Storms**), and must hold a **hard Foreign Key link to the exact `WeatherReading` row** that triggered them so an inspector 3 months later can audit why an alert fired.
- **What it demands:** Safe transactional `UPDATE`s, composite filtering indexes, conditional uniqueness constraints, and cross-shape Foreign Key integrity (`Alert → WeatherReading`).

---

## 3. Evaluating the Full Spectrum of Database Paradigms

We evaluated six distinct database categories—beyond just standard SQL vs. NoSQL—against our 4 data shapes and the mandatory **Dapper** constraint:

| Database Paradigm | Representative Engines | Where It Shines | Why It Fails or Loses on Trade-Offs Here | Verdict |
| :--- | :--- | :--- | :--- | :--- |
| **1. Document / Wide-Column NoSQL** | MongoDB, Cassandra, DynamoDB | Flexible nested JSON storage; horizontal document scaling. | **Incompatible with Dapper (`IDbConnection`)**; weak multi-entity relational joins; awkward multi-row ACID locking for stock capacity & overdraw checks. | **Rejected** |
| **2. Pure Standalone Time-Series DB** | InfluxDB, QuestDB | Extreme telemetry ingestion (millions of writes/sec). | No/weak Foreign Keys (`Alert → WeatherReading` audit link breaks); poor or unsupported in-place `UPDATE`s for `Alert` states; weak ACID stock-ledger locking; InfluxDB cannot use Dapper, and QuestDB’s PGWire lacks relational constraints. | **Rejected** |
| **3. Pure Ledger / Event-Store DB** | EventStoreDB, ImmuDB | Cryptographic or event-sourced append-only history for `StockMovement`. | Painful for 5-dimension relational filtering (`Alerts` by location, room, severity, state, date) and **not Dapper SQL native**. | **Rejected** |
| **4. Polyglot Persistence (Two Databases)** | Relational DB (Postgres/SQL Server) + Time-Series DB (InfluxDB) | Specialized engine per workload shape. | **Over-engineering trap:** Destroys cross-DB Foreign Keys (`Alert → WeatherReading`), splits transactions, violates "all data access via Dapper" on the NoSQL/TSDB side, and doubles clean-machine setup failure risk for 29k–96k rows/day. | **Rejected** |
| **5. Traditional Relational (RDBMS)** | MySQL, Microsoft SQL Server | 100% Dapper native, strong ACID transactions and relational joins. | **MySQL** lacks partial/filtered unique indexes (making DB-enforced anti-alert-storm rules clumsy). **SQL Server** is strong (has Filtered Indexes & Temporal Tables) but has a 10 GB Express limit, Windows-only LocalDB, and a heavy ~2 GB Docker footprint. | **Runner-Up (SQL Server)** |
| **6. Multi-Model Relational Engine** | **Pure PostgreSQL** *(vs. PostgreSQL + TimescaleDB)* | **100% Dapper (`Npgsql`)**, full ACID ledger, partial unique indexes, `TIMESTAMPTZ`, BRIN/partitioned time-series—all in **one lightweight engine**. | TimescaleDB extension introduces hypertable Foreign Key + chunk-retention conflicts and clean-machine binary install risk (detailed below). **Pure PostgreSQL has no such downside.** | **Selected (Pure PostgreSQL)** |

---

## 4. Deep Dive A: Why Pure PostgreSQL Beats PostgreSQL + TimescaleDB

Because `WeatherReading` is time-series data, **PostgreSQL + TimescaleDB** looks tempting on paper. Deeper investigation into TimescaleDB’s architecture exposed three concrete reasons to reject the extension in favor of **Pure PostgreSQL**:

### 1. The Foreign Key & Retention Trap (`Alert → WeatherReading`)
- **The Requirement:** Every `Alert` must maintain a link to the exact `WeatherReading` that caused it, and answer audit queries 3+ months later.
- **What Happens in TimescaleDB:**
  1. TimescaleDB splits a `weather_reading` hypertable into physical child tables called **chunks** partitioned by time.
  2. Any Primary or Unique Key on a hypertable **must include the partitioning timestamp** (forcing `PRIMARY KEY (id, applies_at)` and forcing `alert` to store a composite foreign key).
  3. Worse, when `alert` (a standard table) holds a Foreign Key referencing `weather_reading` (a hypertable), TimescaleDB propagates that constraint to the underlying chunks. When TimescaleDB’s flagship feature—**automated retention (`drop_chunks()`)**—attempts to drop an old time chunk, **PostgreSQL aborts the drop with a foreign-key dependency error** if *any* historical alert references a reading in that chunk.
- **How Pure PostgreSQL Solves It Cleanly:** Standard `PRIMARY KEY (id)` on `weather_reading`, standard `FOREIGN KEY (weather_reading_id)` on `alert`, fast composite B-Tree + **BRIN (Block Range) indexes**, and targeted purge SQL (`DELETE FROM weather_reading wr WHERE kind = 'Forecast' AND applies_at < ... AND NOT EXISTS (SELECT 1 FROM alert a WHERE a.weather_reading_id = wr.id)`) that bounds growth without ever breaking a single audit link.

### 2. Benchmark Reality at Our Scale (10M–35M Rows/Year vs. 100M+ Rows)
- Published PostgreSQL vs. TimescaleDB benchmarks show **near-zero performance difference below 10M–50M rows** (and plain PostgreSQL avoids hypertable chunk-catalog planning overhead on smaller datasets).
- TimescaleDB’s 10×–20× write advantage only emerges at **100M–1B+ rows** (tens of thousands of rows inserted *per second*). Our workload writes **~1,200 rows per hourly tick** (or ~1,000 rows per 15-minute tick)—which Pure PostgreSQL inserts in **under 5 milliseconds**.

### 3. Clean-Machine Demo Safety + Zero-Code Upgrade Path
- If an evaluator runs our project on a clean Windows or Linux machine with standard PostgreSQL installed (without a custom Timescale Docker image), `CREATE EXTENSION timescaledb;` **crashes database initialization** unless matching C-extension binaries were manually installed.
- **Future Scalability Escape Hatch:** Because TimescaleDB speaks standard PostgreSQL over the exact same `Npgsql` + `Dapper` driver, starting on Pure PostgreSQL gives us **zero setup fragility today** and a **zero-C#-driver-change upgrade path** if the business ever scales to 10,000 cities and billions of readings.

---

## 5. Deep Dive B: Pure PostgreSQL (`Npgsql`) vs. SQL Server (`SqlClient`) with Dapper

Both engines work cleanly with `.NET 8 / .NET 9` and Dapper. Here is the engineering comparison that tipped the decision to PostgreSQL:

| Dimension | Pure PostgreSQL (`Npgsql` + Dapper) | Microsoft SQL Server (`Microsoft.Data.SqlClient` + Dapper) |
| :--- | :--- | :--- |
| **Driver & Throughput (.NET 8/9)** | **Slight Edge.** `Npgsql` uses a low-allocation binary wire protocol with native command batching (`NpgsqlBatch`) and routinely leads TechEmpower `.NET` relational benchmarks. | **Very Close Second.** Mature TDS driver; < 1 ms difference on typical single-row OLTP queries, slightly higher memory footprint. |
| **Bulk Weather Inserts** | **`NpgsqlBinaryImporter` (`COPY`)** or multi-row parameterized Dapper `INSERT`—blazing fast with minimal boilerplate. | **`SqlBulkCopy`** or Table-Valued Parameters (TVPs); TVPs require extra custom `DataTable`/record plumbing in Dapper. |
| **Stopping Alert Storms (DB Level)** | **Partial Unique Index** (`WHERE state <> 'Resolved'`) paired with **`INSERT ... ON CONFLICT DO UPDATE`**—a single atomic statement free of race conditions. | **Filtered Unique Index** (`WHERE State <> 'Resolved'`), but T-SQL `MERGE` has documented concurrency bugs under load, requiring multi-step `UPDLOCK, HOLDLOCK` transactions. |
| **Stock Ledger Concurrency** | **`pg_advisory_xact_lock(room_id, product_id)`** locks a specific `(room, product)` pair cleanly inside a transaction—even when zero movement rows exist yet for that product! | Requires `sp_getapplock` (verbose return-code handling) or `SERIALIZABLE` range locks that increase deadlock risk. |
| **Time Zones (`Problem #4`)** | **`TIMESTAMPTZ`** normalizes and stores 64-bit **UTC microseconds** internally; `Npgsql` 6+ rejects non-UTC `DateTime` mistakes automatically. | **`DATETIMEOFFSET`** (10 bytes) or `DATETIME2` (no timezone enforcement—relies purely on developer discipline). |
| **Licensing, Limits & Clean Machine** | **100% Free & Unlimited.** ~60 MB idle RAM; tiny ~80 MB `postgres:16-alpine` Docker image (boots in 2s on Windows, macOS, Linux) or native installer. | **SQL Server Express caps DBs at 10 GB**; LocalDB is Windows-only (breaks macOS/Linux teammates); Linux Docker container requires ~2 GB RAM. |
| **Dapper Naming Ergonomics** | PostgreSQL `snake_case` (`room_id`) maps automatically to C# `PascalCase` (`RoomId`) via **one startup line**: `DefaultTypeMap.MatchNamesWithUnderscores = true;`. | `PascalCase` columns match C# out of the box; strong SSMS integration on Windows. |

---

## 6. How PostgreSQL Directly Enforces Project 2’s Hardest Rules

Rather than trusting application `if`-statements alone (which fail when two requests or workers race), our PostgreSQL choice lets the **database engine itself** guarantee core business invariants:

1. **Zero Alert Storms Under Concurrency:**
   ```sql
   CREATE UNIQUE INDEX ux_alert_active
       ON alert (room_id, rule_id, source_type)
       WHERE state IN ('Open', 'Acknowledged');
   ```
   Even if two worker threads evaluate a 4-day heatwave at the exact same millisecond, PostgreSQL physically prevents a second active alert row and turns the collision into an atomic `ON CONFLICT DO UPDATE`.
2. **Zero Negative Stock or Unchecked Overdraws:**
   Inside a Dapper transaction, calling `SELECT pg_advisory_xact_lock(@roomId, @productId);` before computing `SUM(...)` and inserting an `Out` movement serializes concurrent withdrawals per `(room, product)` without locking unrelated rooms, and releases automatically on `COMMIT`/`ROLLBACK`.
3. **Immutable Ledger Enforcement:**
   Revoking `UPDATE` and `DELETE` privileges (or enforcing an append-only trigger) on `stock_movement` turns *"current stock is derived from movements, never edited directly"* into a hard database rule.
4. **Exact Math & Honest UTC Timestamps:**
   Using `NUMERIC` (mapped to C# `decimal`) avoids IEEE-754 floating-point boundary bugs (`39.9999999994` vs `40.0`), and `TIMESTAMPTZ` ensures every weather reading, movement, and alert is stored unambiguously in UTC while `location.iana_timezone` handles local display/date edges.

---

## 7. Short Answers for the Viva

- **Why didn’t you use a NoSQL database like MongoDB?**
  First, the brief mandates **Dapper** for all data access, and Dapper is an ADO.NET SQL micro-ORM (`IDbConnection`). Second, our domain relies heavily on relational joins, Foreign Key audit trails (`Alert → WeatherReading`), and ACID ledger locks for `StockMovement`.
- **Weather readings are time-series data—why didn’t you use InfluxDB or TimescaleDB?**
  At 25–40 cities, we insert roughly **29,000 to 96,000 weather rows per day** (~10M–35M rows/year)—around 5 milliseconds of work per batch in plain PostgreSQL. Standalone TSDBs break our `Alert → WeatherReading` Foreign Key and Dapper requirement, while TimescaleDB’s hypertable chunks conflict with incoming Foreign Keys during `drop_chunks()` retention and add C-extension setup fragility on a clean machine. Because TimescaleDB uses `Npgsql`, we still keep a zero-code-change upgrade path if volume ever hits billions of rows.
- **Why not use two databases (Polyglot Persistence: SQL for rooms/stock + Time-Series DB for weather)?**
  Two databases destroy referential integrity between `Alert` and the `WeatherReading` that caused it, complicate transactions, risk violating the "all access via Dapper" rule, and double failure points when running on a clean machine—all for zero gain at < 100k rows/day.
- **Why PostgreSQL over SQL Server or MySQL?**
  MySQL lacks **partial unique indexes**, which we rely on to block duplicate active alerts at the database level. Compared to SQL Server, PostgreSQL has no 10 GB Express cap, runs identically on Windows/macOS/Linux in an 80 MB container, offers atomic `INSERT ... ON CONFLICT DO UPDATE` without `MERGE` concurrency bugs, provides lightweight `pg_advisory_xact_lock` for empty-room stock checks, and enforces strict UTC with `TIMESTAMPTZ` + `Npgsql`.
- **How do you map PostgreSQL `snake_case` columns to C# `PascalCase` classes in Dapper?**
  One global setting at application startup: `Dapper.DefaultTypeMap.MatchNamesWithUnderscores = true;`, or explicit column aliases in SQL projections.

---

## 8. Key Terms Explained

| Term | What it means | Why Piece 2 uses or mentions it |
| :--- | :--- | :--- |
| **ADO.NET / `IDbConnection`** | .NET’s foundational SQL database connection interface. | Dapper extends `IDbConnection`, which rules out non-SQL drivers like MongoDB or native InfluxDB. |
| **`Npgsql`** | The official open-source .NET ADO.NET data provider for PostgreSQL. | Connects our C# Dapper repositories to PostgreSQL with high-throughput binary pipelining. |
| **ACID Transactions** | Atomicity, Consistency, Isolation, Durability—all steps succeed together or roll back cleanly. | Essential so a stock balance check and ledger `INSERT` (or alert creation + audit event) never half-complete. |
| **Partial Unique Index** | A `UNIQUE` constraint that applies only to rows matching a `WHERE` filter. | Enforces *at most one* active (`Open` or `Acknowledged`) alert per room/rule while allowing unlimited historical `Resolved` alerts. |
| **`ON CONFLICT DO UPDATE`** | PostgreSQL’s atomic "upsert" syntax. | Updates an existing active alert instead of crashing or duplicating when a heatwave persists across ticks. |
| **`pg_advisory_xact_lock`** | A lightweight, application-keyed lock inside PostgreSQL that automatically releases when the transaction ends. | Serializes concurrent stock withdrawals for a specific `(room_id, product_id)` pair so stock never goes negative. |
| **BRIN Index** | Block Range Index—a tiny index designed for naturally time-ordered append-only columns. | Indexes tens of millions of chronological `weather_reading` rows using ~1% of a standard B-Tree’s memory. |
| **Hypertable & Chunks** | TimescaleDB’s abstraction that splits one logical time-series table into many physical time-partitioned child tables. | Rejected because incoming Foreign Keys (`Alert → WeatherReading`) block automated `drop_chunks()` retention. |
| **Polyglot Persistence** | Using two or more different database engines inside the same application. | Rejected because losing cross-DB Foreign Keys and clean-machine simplicity is a bad trade-off at < 100k rows/day. |
| **`TIMESTAMPTZ`** | PostgreSQL timestamp with time zone, normalized and stored internally as 64-bit UTC. | Eliminates timezone bugs when rooms sit in different cities or weather providers return offset timestamps. |
