-- ColdWatch 003_SeedMoreData.sql (extended demo data for dashboard, alerts, rooms, weather and stock)

-- Extra storage rooms across the remaining seeded cities
INSERT INTO storage_room (name, location_id, capacity, capacity_unit, status)
SELECT v.n, l.id, v.c, v.u, v.s
FROM (VALUES
  ('Faisalabad Cold Room A', 'Faisalabad', 12000, 'kg',   'Operational'),
  ('Multan Cold Room A',     'Multan',     18000, 'kg',   'Operational'),
  ('Islamabad Vaccine Vault','Islamabad',   2000, 'dose', 'Operational'),
  ('Peshawar Cold Room A',   'Peshawar',    9000, 'kg',   'Maintenance'),
  ('Karachi Freezer B',      'Karachi',    10000, 'kg',   'Offline')
) v(n, loc, c, u, s)
JOIN location l ON l.name = v.loc;

-- Requirements for the new rooms
INSERT INTO room_requirement (room_id, min_temp_c, max_temp_c, min_humidity, max_humidity, ambient_min_c, ambient_max_c, effective_from, created_by)
SELECT r.id, v.a, v.b, v.c, v.d, v.e, v.f, DATE '2026-01-01',
       (SELECT id FROM app_user WHERE username = 'admin')
FROM (VALUES
  ('Faisalabad Cold Room A',   2,  8, 80, 95,  -5, 44),
  ('Multan Cold Room A',       2,  8, 80, 95,  -2, 46),
  ('Islamabad Vaccine Vault',  2,  8, 30, 70,  -5, 40),
  ('Peshawar Cold Room A',     2,  8, 80, 95,  -8, 42),
  ('Karachi Freezer B',      -22,-16, 70, 90,   5, 42)
) v(n, a, b, c, d, e, f)
JOIN storage_room r ON r.name = v.n;

-- Weather fetches (Peshawar and Quetta are older so the dashboard shows both LIVE and STALE)
INSERT INTO weather_fetch (location_id, fetched_at, success, http_status, error)
SELECT l.id, now() - make_interval(mins => v.mins_ago), TRUE, 200, NULL
FROM (VALUES
  ('Lahore',     15),
  ('Faisalabad', 20),
  ('Multan',     25),
  ('Islamabad',  30),
  ('Karachi',    35),
  ('Peshawar',  190),
  ('Quetta',    240)
) v(loc, mins_ago)
JOIN location l ON l.name = v.loc;

-- Latest outdoor observations linked to their weather_fetch rows
INSERT INTO weather_reading (location_id, weather_fetch_id, applies_at, fetched_at, temperature_c, humidity_pct, kind)
SELECT wf.location_id, wf.id, wf.fetched_at, wf.fetched_at, v.temp_c, v.hum, 'Observation'
FROM (VALUES
  ('Lahore',     45.5, 34),
  ('Faisalabad', 41.0, 48),
  ('Multan',     44.2, 29),
  ('Islamabad',  34.8, 52),
  ('Karachi',    39.5, 76),
  ('Peshawar',   37.2, 41),
  ('Quetta',     28.6, 22)
) v(loc, temp_c, hum)
JOIN location l ON l.name = v.loc
JOIN LATERAL (
  SELECT id, location_id, fetched_at
  FROM weather_fetch
  WHERE location_id = l.id
  ORDER BY fetched_at DESC
  LIMIT 1
) wf ON TRUE;

-- Short horizon forecast readings
INSERT INTO weather_reading (location_id, weather_fetch_id, applies_at, fetched_at, temperature_c, humidity_pct, kind)
SELECT wf.location_id, wf.id, wf.fetched_at + make_interval(hours => v.hrs), wf.fetched_at, v.temp_c, v.hum, 'Forecast'
FROM (VALUES
  ('Lahore',     3, 46.8, 31),
  ('Multan',     4, 47.1, 27),
  ('Karachi',    6, 40.2, 81),
  ('Faisalabad', 6, 42.5, 92)
) v(loc, hrs, temp_c, hum)
JOIN location l ON l.name = v.loc
JOIN LATERAL (
  SELECT id, location_id, fetched_at
  FROM weather_fetch
  WHERE location_id = l.id
  ORDER BY fetched_at DESC
  LIMIT 1
) wf ON TRUE;

-- Realistic stock ledger movements (compatible units and conditions)
INSERT INTO stock_movement (room_id, product_id, quantity, direction, occurred_at, recorded_by, note)
SELECT r.id, p.id, v.qty, v.dir, now() - make_interval(hours => v.hrs_ago), u.id, v.note
FROM (VALUES
  ('Lahore Cold Room A',     'Potatoes',    4500, 'In',  96, 'Weekly farm intake'),
  ('Lahore Cold Room A',     'Fresh fruit', 2200, 'In',  72, 'Seasonal crate delivery'),
  ('Lahore Cold Room A',     'Potatoes',     800, 'Out', 24, 'Retail dispatch'),
  ('Lahore Freezer B',       'Frozen meat', 3200, 'In',  84, 'Cold chain pallet receipt'),
  ('Lahore Freezer B',       'Frozen meat',  600, 'Out', 18, 'Hotel order dispatch'),
  ('Karachi Cold Room A',    'Potatoes',    5000, 'In', 120, 'Port wholesale batch'),
  ('Karachi Cold Room A',    'Fresh fruit', 1800, 'In',  48, 'Orchard delivery'),
  ('Quetta Cold Room A',     'Fresh fruit', 2500, 'In',  60, 'Regional orchard intake'),
  ('Faisalabad Cold Room A', 'Potatoes',    3600, 'In',  66, 'Local market buffer stock'),
  ('Multan Cold Room A',     'Fresh fruit', 4200, 'In',  36, 'Export staging batch'),
  ('Islamabad Vaccine Vault','Vaccines',     850, 'In',  90, 'Immunization supply batch'),
  ('Islamabad Vaccine Vault','Vaccines',     120, 'Out', 12, 'Clinic distribution')
) v(room_name, prod_name, qty, dir, hrs_ago, note)
JOIN storage_room r ON r.name = v.room_name
JOIN product p ON p.name = v.prod_name
JOIN app_user u ON u.username = 'admin';

-- Seeded alerts across Open, Acknowledged and Resolved states
INSERT INTO alert (
  room_id, rule_id, source_type, severity, state,
  raised_at, updated_at, resolved_at, resolution_reason,
  weather_reading_id, room_requirement_id, threshold_snapshot,
  repeat_count, rule_version, rule_snapshot, stock_snapshot, last_evaluated_at
)
SELECT
  r.id,
  ar.id,
  v.source_type,
  v.severity,
  v.state,
  now() - make_interval(mins => v.raised_mins),
  now() - make_interval(mins => v.updated_mins),
  CASE WHEN v.state = 'Resolved' THEN now() - make_interval(mins => v.updated_mins) ELSE NULL END,
  v.res_reason,
  wr.id,
  rr.id,
  v.threshold_val,
  v.repeats,
  ar.version,
  jsonb_build_object('rule', ar.code, 'roomRatingC', rr.ambient_max_c, 'condition', ar.condition),
  jsonb_build_object('room', r.name),
  now() - make_interval(mins => v.updated_mins)
FROM (VALUES
  ('Lahore Cold Room A',     'HEAT_C',       'Observation', 'Critical', 'Open',         40, 15, NULL,                                     45.0, 2),
  ('Multan Cold Room A',     'HEAT_C',       'Forecast',    'Critical', 'Open',         55, 25, NULL,                                     46.0, 1),
  ('Karachi Cold Room A',    'HEAT_W',       'Observation', 'Warning',  'Open',         70, 35, NULL,                                     39.0, 1),
  ('Faisalabad Cold Room A', 'HUMID_HIGH_W', 'Forecast',    'Warning',  'Open',         65, 20, NULL,                                     90.0, 1),
  ('Quetta Cold Room A',     'STALE_W',      'StaleData',   'Warning',  'Acknowledged',180, 90, NULL,                                      6.0, 1),
  ('Lahore Freezer B',       'COLD_W',       'Observation', 'Warning',  'Resolved',    360,120, 'Ambient temperature returned to range.', -2.0, 1)
) v(room_name, rule_code, source_type, severity, state, raised_mins, updated_mins, res_reason, threshold_val, repeats)
JOIN storage_room r ON r.name = v.room_name
JOIN alert_rule ar ON ar.code = v.rule_code AND ar.is_active = TRUE
JOIN LATERAL (
  SELECT id, ambient_max_c
  FROM room_requirement
  WHERE room_id = r.id
  ORDER BY effective_from DESC
  LIMIT 1
) rr ON TRUE
LEFT JOIN LATERAL (
  SELECT id
  FROM weather_reading
  WHERE location_id = r.location_id
    AND (v.source_type = 'StaleData' OR kind = v.source_type)
  ORDER BY applies_at DESC
  LIMIT 1
) wr ON TRUE;

-- Acknowledgement record for the acknowledged alert
INSERT INTO alert_acknowledgement (alert_id, user_id, acknowledged_at, note)
SELECT a.id, u.id, a.updated_at, 'Investigating delayed weather feed for Quetta.'
FROM alert a
JOIN app_user u ON u.username = 'manager'
WHERE a.state = 'Acknowledged';

-- Alert history events
INSERT INTO alert_event (alert_id, event_type, occurred_at, actor_user_id, payload)
SELECT a.id, 'Raised', a.raised_at, NULL, jsonb_build_object('severity', a.severity, 'source', a.source_type)
FROM alert a;

INSERT INTO alert_event (alert_id, event_type, occurred_at, actor_user_id, payload)
SELECT a.id, 'Acknowledged', a.updated_at, u.id, jsonb_build_object('note', 'Investigating delayed weather feed for Quetta.')
FROM alert a
JOIN app_user u ON u.username = 'manager'
WHERE a.state = 'Acknowledged';

INSERT INTO alert_event (alert_id, event_type, occurred_at, actor_user_id, payload)
SELECT a.id, 'Resolved', a.resolved_at, u.id, jsonb_build_object('reason', a.resolution_reason)
FROM alert a
JOIN app_user u ON u.username = 'admin'
WHERE a.state = 'Resolved';
