-- ColdWatch 001_InitialSchema.sql  (Aleezay: Pieces 1 and 4)
-- All timestamps are TIMESTAMPTZ (UTC). All measures are NUMERIC.

CREATE TABLE role (
  id   SMALLINT PRIMARY KEY,
  name TEXT NOT NULL UNIQUE CHECK (name IN ('Operator','RegionalManager','Admin'))
);

CREATE TABLE location (
  id            INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
  name          TEXT NOT NULL UNIQUE,
  latitude      NUMERIC(8,5) NOT NULL CHECK (latitude  BETWEEN -90  AND 90),
  longitude     NUMERIC(8,5) NOT NULL CHECK (longitude BETWEEN -180 AND 180),
  provider_key  TEXT NOT NULL,              -- what Open-Meteo needs, e.g. "31.5204,74.3587"
  iana_timezone TEXT NOT NULL DEFAULT 'Asia/Karachi',
  region        TEXT NOT NULL,
  is_active     BOOLEAN NOT NULL DEFAULT TRUE
);

CREATE TABLE app_user (
  id            INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
  public_id     UUID NOT NULL DEFAULT gen_random_uuid() UNIQUE,
  username      TEXT NOT NULL UNIQUE,
  password_hash TEXT NOT NULL,
  role_id       SMALLINT NOT NULL REFERENCES role(id),
  is_active     BOOLEAN NOT NULL DEFAULT TRUE,
  created_at    TIMESTAMPTZ NOT NULL DEFAULT now()
);

-- Which location / region a user may see. NULL location_id + region = all of that region.
CREATE TABLE user_scope (
  id          INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
  user_id     INT NOT NULL REFERENCES app_user(id) ON DELETE CASCADE,
  location_id INT REFERENCES location(id),
  region      TEXT,
  CHECK (location_id IS NOT NULL OR region IS NOT NULL)
);
CREATE INDEX ix_user_scope_user ON user_scope (user_id);

CREATE TABLE storage_room (
  id          INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
  name        TEXT NOT NULL,
  location_id INT NOT NULL REFERENCES location(id),
  capacity    NUMERIC(14,3) NOT NULL CHECK (capacity > 0),
  capacity_unit TEXT NOT NULL DEFAULT 'kg',
  status      TEXT NOT NULL DEFAULT 'Operational' CHECK (status IN ('Operational','Maintenance','Offline')),
  UNIQUE (location_id, name)
);

-- Append-only versions. A change is a NEW row with a later effective_from.
CREATE TABLE room_requirement (
  id             INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
  room_id        INT NOT NULL REFERENCES storage_room(id),
  min_temp_c     NUMERIC(5,2) NOT NULL,
  max_temp_c     NUMERIC(5,2) NOT NULL,
  min_humidity   NUMERIC(5,2) NOT NULL CHECK (min_humidity BETWEEN 0 AND 100),
  max_humidity   NUMERIC(5,2) NOT NULL CHECK (max_humidity BETWEEN 0 AND 100),
  ambient_min_c  NUMERIC(5,2) NOT NULL,   -- plant's rated OUTDOOR range (our assumption A1)
  ambient_max_c  NUMERIC(5,2) NOT NULL,
  effective_from DATE NOT NULL,           -- local date at the room's location
  created_by     INT REFERENCES app_user(id),
  created_at     TIMESTAMPTZ NOT NULL DEFAULT now(),
  CHECK (min_temp_c < max_temp_c),
  CHECK (min_humidity <= max_humidity),
  CHECK (ambient_min_c < ambient_max_c),
  UNIQUE (room_id, effective_from)
);
CREATE INDEX ix_room_requirement_lookup ON room_requirement (room_id, effective_from DESC);

CREATE TABLE product (
  id           INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
  name         TEXT NOT NULL UNIQUE,
  unit         TEXT NOT NULL,
  min_temp_c   NUMERIC(5,2) NOT NULL,
  max_temp_c   NUMERIC(5,2) NOT NULL,
  min_humidity NUMERIC(5,2) NOT NULL CHECK (min_humidity BETWEEN 0 AND 100),
  max_humidity NUMERIC(5,2) NOT NULL CHECK (max_humidity BETWEEN 0 AND 100),
  is_active    BOOLEAN NOT NULL DEFAULT TRUE,
  CHECK (min_temp_c < max_temp_c),
  CHECK (min_humidity <= max_humidity)
);

-- Append-only ledger. Balance = SUM of movements, never stored.
CREATE TABLE stock_movement (
  id          BIGINT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
  room_id     INT NOT NULL REFERENCES storage_room(id),
  product_id  INT NOT NULL REFERENCES product(id),
  quantity    NUMERIC(14,3) NOT NULL CHECK (quantity > 0),
  direction   TEXT NOT NULL CHECK (direction IN ('In','Out')),
  occurred_at TIMESTAMPTZ NOT NULL,                 -- when it physically happened
  recorded_at TIMESTAMPTZ NOT NULL DEFAULT now(),   -- when it was entered
  recorded_by INT NOT NULL REFERENCES app_user(id),
  note        TEXT
);
CREATE INDEX ix_stock_room_product_time ON stock_movement (room_id, product_id, occurred_at);

CREATE FUNCTION trg_stock_movement_immutable() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
  RAISE EXCEPTION 'stock_movement is append-only: % is not allowed', TG_OP USING ERRCODE = 'restrict_violation';
END $$;
CREATE TRIGGER stock_movement_no_update BEFORE UPDATE OR DELETE ON stock_movement
  FOR EACH ROW EXECUTE FUNCTION trg_stock_movement_immutable();

-- ===== Tables owned by teammates' modules (created here so one migration unblocks everyone) =====
CREATE TABLE weather_fetch (
  id          BIGINT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
  location_id INT NOT NULL REFERENCES location(id),
  fetched_at  TIMESTAMPTZ NOT NULL DEFAULT now(),
  success     BOOLEAN NOT NULL,
  http_status INT,
  error       TEXT
);
CREATE INDEX ix_weather_fetch_loc_time ON weather_fetch (location_id, fetched_at DESC);

CREATE TABLE weather_reading (
  id              BIGINT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
  location_id     INT NOT NULL REFERENCES location(id),
  weather_fetch_id BIGINT REFERENCES weather_fetch(id),
  applies_at      TIMESTAMPTZ NOT NULL,
  fetched_at      TIMESTAMPTZ NOT NULL,
  temperature_c   NUMERIC(5,2) NOT NULL,
  humidity_pct    NUMERIC(5,2) NOT NULL CHECK (humidity_pct BETWEEN 0 AND 100),
  kind            TEXT NOT NULL CHECK (kind IN ('Observation','Forecast')),
  UNIQUE (location_id, kind, applies_at, fetched_at)
);

-- Shape follows docs/Piece_6 (Metric, Operator, Severity, EvaluationSource, IsActive, audit timestamps).
-- threshold_margin is measured from the ROOM's own limit (e.g. HEAT_W: ambient_max_c - 3), see the spec rule table.
CREATE TABLE alert_rule (
  id           INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
  code         TEXT NOT NULL,                 -- HEAT_W, HEAT_C, COLD_W ...
  rule_name    TEXT NOT NULL,
  version      INT NOT NULL DEFAULT 1,
  condition    TEXT NOT NULL CHECK (condition IN ('Heat','Cold','HumidHigh','HumidLow','StaleData')),
  metric       TEXT CHECK (metric IN ('Temperature','Humidity')),   -- NULL for StaleData
  operator     TEXT CHECK (operator IN ('GreaterThan','GreaterThanOrEqual','LessThan','LessThanOrEqual')),
  threshold_margin NUMERIC(6,2) NOT NULL,     -- distance from the room limit; 3 means limit -/+ 3
  sustained_hours INT NOT NULL CHECK (sustained_hours > 0),
  horizon_hours   INT NOT NULL CHECK (horizon_hours > 0),
  evaluation_source TEXT NOT NULL DEFAULT 'Both' CHECK (evaluation_source IN ('Forecast','Observation','Both')),
  severity     TEXT NOT NULL CHECK (severity IN ('Warning','Critical')),
  is_active    BOOLEAN NOT NULL DEFAULT TRUE,
  created_at   TIMESTAMPTZ NOT NULL DEFAULT now(),
  updated_at   TIMESTAMPTZ NOT NULL DEFAULT now(),
  UNIQUE (code, version)
);
CREATE UNIQUE INDEX ux_alert_rule_active_code ON alert_rule (code) WHERE is_active = TRUE;

CREATE TABLE alert (
  id                 BIGINT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
  room_id            INT NOT NULL REFERENCES storage_room(id),
  rule_id            INT NOT NULL REFERENCES alert_rule(id),
  source_type        TEXT NOT NULL CHECK (source_type IN ('Observation','Forecast','StaleData')),
  severity           TEXT NOT NULL CHECK (severity IN ('Warning','Critical')),
  state              TEXT NOT NULL DEFAULT 'Open' CHECK (state IN ('Open','Acknowledged','Resolved')),
  raised_at          TIMESTAMPTZ NOT NULL DEFAULT now(),
  updated_at         TIMESTAMPTZ NOT NULL DEFAULT now(),
  resolved_at        TIMESTAMPTZ,
  resolution_reason  TEXT,
  weather_reading_id BIGINT REFERENCES weather_reading(id),
  room_requirement_id INT REFERENCES room_requirement(id),
  threshold_snapshot NUMERIC(6,2),
  repeat_count       INT NOT NULL DEFAULT 1,
  rule_version       INT,                                  -- snapshot: which rule version fired
  rule_snapshot      JSONB NOT NULL DEFAULT '{}'::jsonb,   -- thresholds as they were when it fired (3-month audit)
  stock_snapshot     JSONB NOT NULL DEFAULT '{}'::jsonb,   -- what was in the room when it fired
  last_evaluated_at  TIMESTAMPTZ NOT NULL DEFAULT now()
);
-- Team-locked dedup rule: one live alert per room + rule + source
CREATE UNIQUE INDEX ux_alert_active ON alert (room_id, rule_id, source_type) WHERE state IN ('Open','Acknowledged');
CREATE INDEX ix_alert_filter ON alert (state, severity, raised_at DESC);
CREATE INDEX ix_alert_updated ON alert (updated_at);
CREATE INDEX ix_alert_room_raised ON alert (room_id, raised_at DESC);

CREATE TABLE alert_acknowledgement (
  id              BIGINT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
  alert_id        BIGINT NOT NULL REFERENCES alert(id),
  user_id         INT NOT NULL REFERENCES app_user(id),
  acknowledged_at TIMESTAMPTZ NOT NULL DEFAULT now(),
  note            TEXT
);
CREATE INDEX ix_alert_ack_alert ON alert_acknowledgement (alert_id);

-- Append-only alert history. Its id is the cursor for consumers that poll for changes.
CREATE TABLE alert_event (
  id            BIGINT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
  alert_id      BIGINT NOT NULL REFERENCES alert(id),
  event_type    TEXT NOT NULL CHECK (event_type IN ('Raised','Repeated','Escalated','Acknowledged','Resolved')),
  occurred_at   TIMESTAMPTZ NOT NULL DEFAULT now(),
  actor_user_id INT REFERENCES app_user(id),
  payload       JSONB NOT NULL DEFAULT '{}'::jsonb
);
CREATE INDEX ix_alert_event_alert ON alert_event (alert_id, id);
