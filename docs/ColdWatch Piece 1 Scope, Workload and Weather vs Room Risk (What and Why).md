# ColdWatch, Piece 1: Scope, Workload and Weather vs Room Risk

Piece 1 answers one question: what exactly is ColdWatch, and what is it not? Every later choice (database, layers, rules) depends on these boundaries. Below, each decision says **WHAT** we decided in our spec and **WHY**, so anyone in the group can explain it in the viva.

## 1. What we are building, in one paragraph

ColdWatch is an **API-only** system, with **Swagger** as its interface. It keeps **master data** for cold-storage rooms, tracks stock going in and out, fetches weather for each city on a schedule, and raises alerts when outdoor weather threatens what is stored in a room.

**WHY this framing:** the brief asks for alerts from weather, but nobody measures the temperature inside the rooms. So the honest product is a risk warning system, not a thermometer. Saying this first stops us from promising more than the data can support.

## 2. In scope and out of scope

### In scope (WHAT we build):
- **Master data:** locations, rooms, room requirements (kept as versions) and products.
- Stock as an **append-only ledger**: current contents of a room, and contents at any past moment.
- A scheduled worker that fetches weather per location and stores every reading.
- A **rule engine** that raises Warning and Critical alerts with a lifecycle: open, acknowledged, resolved.
- An Alert API (list, filter, acknowledge, resolve, explain) plus an event feed for other systems.
- **JWT** login with three roles, **Dapper**-only data access, and **Swagger**.

### Out of scope on purpose:
- Indoor sensors and **IoT** data.
- Pushing alerts by email, SMS or **webhook** (consumers poll in v1).
- A web or mobile front end, refresh tokens, password reset, multi-factor login.
- Batch or lot tracking, expiry dates, atomic room-to-room transfers.
- **High availability**, multi-region deployment, **multi-tenancy**.

### WHY draw the line here:
- The brief only requires an **API**, so a front end adds work and nothing to the marks.
- **Polling** instead of push removes a whole delivery system (retries, subscriber management) that a student project cannot test properly.
- Each out-of-scope item is named, not forgotten. Naming it shows we considered it, and the data model leaves room to add it later (for example a `room_reading` table for sensors).

## 3. Workload profile

**WHAT we assumed (assumption A6):** about 200 rooms in about 25 cities, with weather fetched hourly. Rooms in the same city share one weather location (A3).

The weather provider (**Open-Meteo**, A4) allows 10,000 lookups per day on its free tier. Sharing a location per city is what keeps us far under that limit:

| Strategy | Provider lookups per day |
| :--- | :--- |
| One call per room every 15 min | 19,200 (over the free limit) |
| One call per room every hour | 4,800 |
| One call per city every hour | 600 |
| One batched request per hourly tick (all 25 cities) | 24 HTTP requests |

### Read versus write, in plain words:
- Writes are steady and machine-driven. Every **hourly tick** the worker inserts one observation plus the forecast hours for each city. My own estimate is roughly 49 rows per city per tick, so about 29,000 rows per day and about 10 million per year. *This estimate is not in the spec yet.*
- Stock movements are a few per room per day, entered by people. Small.
- Reads are light and targeted: operators checking a room, and consumer systems polling the alert feed every 30 to 60 seconds. Each poll is one **indexed lookup**.
- All data is **append-only**. Readings and stock movements are never edited, so there are no update conflicts to design around.

**WHY this matters:** at this size, an ordinary **relational database** is enough. That is why the spec picks **PostgreSQL** and rejects a **time-series database** as overkill, and why it uses no **message broker**. The workload is a few dozen cities and hourly ticks, so extra infrastructure would add cost with no benefit.

**Gap to close:** the spec states the city and room counts and the lookup numbers, but not an explicit read-to-write ratio. A one-line statement (write-heavy by row count, read-light, all appends) would complete this piece.

## 4. How outdoor weather relates to indoor room risk

**WHAT we decided (assumption A1):** there are no indoor sensors, so we never measure the room. Each room has a design rating for the outdoor range its cooling plant can handle (`ambient_max_c` and `ambient_min_c`). A rule compares outdoor weather with that rating and raises a risk alert.

### Examples from our rule table:
- `HEAT_W` (Warning): outdoor temperature at or above `ambient_max_c` minus 3 °C for 3 hours in a row, anywhere in the next 48 hours.
- `HEAT_C` (Critical): outdoor temperature at or above `ambient_max_c` for 2 hours in a row, observed now or forecast to start within 6 hours.
- A room rated for 45 °C outdoors in Lahore does not alert at 40 °C. The room’s own rating decides, not a national number.
- A humidity rule can never fire for a room whose limit is above 90 %, because outdoor humidity cannot exceed 100 %.

### WHY this design:
- It is the only honest option with the data we have. Weather is the one signal the brief gives us.
- Using the room’s own rating makes the rule fair for every room and city. Thresholds are rows in an `alert_rule` table, so they can change without a deployment.
- Only near-term forecasts (within 6 hours) can raise Critical. A forecast 40 hours away will be revised several times, so it can only warn.

**The cost, which we state openly (risk 1 in the spec):** outdoor weather is a **proxy**. Alerts can be **false positives**, and they can miss a broken compressor. That is why we call them risk alerts, not measurements, and why sensors would be added later as a new rule type.

## 5. Product requirements versus room requirements

The brief gives conditions to both products (what they need) and rooms (what they offer). Two sets of numbers can disagree, so we need a rule for which one wins.

### WHAT our spec does:
- **At the door:** stock-in is rejected with a **422** error if the room’s temperature and humidity band does not sit inside the product’s own band. The product decides whether it may enter.
- **After entry:** alerts are evaluated against the room’s requirement, the version in force at that time. Room requirements are never edited. A change inserts a new row with a new `effective_from` date, so history stays intact.
- **For audit:** each alert stores a snapshot of the rule, the requirement version and the stock in the room when it fired.

### WHY:
- A room cannot be moved or changed per product, so the check belongs at the moment stock arrives. That prevents storing something in a room that can never suit it.
- Alerts watch the room because the plant and its rating are what weather actually affects. One alert per room and condition also avoids a storm of duplicate alerts, one per product.
- Versioned requirements let us answer “why did this fire three months ago” with the exact thresholds that applied then.

**Gap to close:** the spec does not say what happens when a room’s requirement is changed later so that products already inside are now out of band. A sensible rule to add and defend: keep the room as the thing being monitored, but when a new requirement version is saved, list the stored products that no longer fit and raise a Warning. *This is my proposal, not something our spec already says.*

## 6. Short answers for the viva

- **Why API-only?** The brief asks for an API; a front end adds work and no marks, and Swagger lets us demonstrate everything.
- **Why risk alerts and not measurements?** We have no indoor sensors, only outdoor weather and each room’s rating.
- **Why one weather call per city?** 25 cities instead of 200 rooms cuts lookups from 4,800 to 600 per day, well under the 10,000 free limit.
- **Why a plain relational database?** The volume is small (about 29,000 weather rows per day by my estimate), all data is append-only, and Dapper needs plain SQL.
- **Which wins, product or room?** The product decides whether stock may enter. The room’s versioned requirement decides when alerts fire.

*Source for every decision above: our ColdWatch Architecture and Design Specification, sections on scope and assumptions (A1 to A6), technology choices, scale and alerting rules. The row estimate and the proposed requirement-change rule are my additions and are marked as such.*

## 7. Key terms explained

Each highlighted word in this doc is explained here in plain language, with why it matters for ColdWatch.

| Term | What it means | Why ColdWatch uses or mentions it |
| :--- | :--- | :--- |
| API | A set of web addresses (endpoints) that other programs call to read or send data. There is no screen, only data. | ColdWatch is an API; other systems and our Swagger page talk to it. |
| API-only | The system has no website or app, just the API. | The brief asks for an API, so we skip a front end. |
| Swagger | A web page, generated from the API, that lists every endpoint and lets you try each one in the browser. | It is our “interface” and our demo tool in the viva. |
| Dapper | A small .NET library that runs SQL you write yourself and turns the rows into C# objects. | The brief makes it mandatory; the SQL stays visible and easy to explain. |
| plain SQL | SQL queries written by hand, not generated by a tool. | Dapper works this way, so every query can be read and defended. |
| JWT | JSON Web Token: a signed text token the server gives after login. The user sends it with each request, and it carries their role. | It is how we do login and decide what Operator, Regional Manager or Admin may do. |
| Master data | Slow-changing reference records, such as locations, rooms and products. | It is the base data that stock and alerts hang on. |
| Append-only ledger | A table where you only add rows and never edit or delete. Stock in a room is the sum of all movements, like a bank statement. | It gives full history and “stock at any past moment” for free. |
| Relational database | Data in tables with rows, linked by keys, queried with SQL. | Our data (rooms, stock, alerts) is naturally linked tables. |
| PostgreSQL | A free, widely used relational database. | It can enforce “one live alert per room and condition” itself and handles time zones well. |
| Time-series database | A database built for huge streams of timestamped readings. | We rejected it: our volume is too small to need one. |
| Open-Meteo | A free public weather service with a web API. | It is our weather source (assumption A4); the free tier is non-commercial. |
| Hourly tick | One scheduled run of the background worker, here once an hour. | Each tick fetches weather and checks the rules. |
| Rule engine | Code that compares readings with thresholds and creates alerts. | It turns weather into Warning and Critical alerts. |
| `alert_rule` | The database table that holds each rule’s thresholds. | Thresholds can be changed without redeploying the code. |
| `ambient_max_c` | The highest outdoor temperature a room’s cooling plant is rated for (`ambient_min_c` is the lowest). | Alerts compare outdoor weather with this rating, not with a national number. |
| Proxy | An indirect signal that stands in for something you cannot measure. | Outdoor weather stands in for indoor conditions. |
| False positive | An alert that fires when nothing is actually wrong. | A known cost of using a proxy, stated openly as risk 1. |
| IoT | Internet of Things: sensors that send readings over the network. | Indoor sensors are out of scope for v1. |
| Webhook (push) | The server calls the consumer’s address when something happens. | Out of scope; consumers poll instead. |
| Polling | The consumer asks the API again and again whether there is anything new. | Simple and testable, at the cost of a small delay. |
| Message broker | Middleware (for example RabbitMQ) that passes messages between services. | We do not need one at this volume. |
| Indexed lookup | A fast database search using an index, like a book’s index. | Each alert poll is one cheap lookup. |
| `effective_from` | The date from which a room requirement version applies. | Requirements are never edited; a new row with a new date keeps history. |
| 422 | The HTTP status “request understood but breaks a rule”. | Returned when a product does not fit the room’s conditions. |
| High availability | Keeping the system running even if a server fails. | Out of scope for a student project. |
| Multi-tenancy | One installation serving several separate companies. | Out of scope; ColdWatch serves one organisation. |
| Viva | The oral exam where you explain and defend your work. | This doc is written so each decision can be explained there. |
