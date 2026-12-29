-- Runs the SAME SQL the repositories use, against the seeded schema. Each check RAISES on failure.
\set ON_ERROR_STOP on
BEGIN;
-- helper ids
CREATE TEMP TABLE ids AS SELECT
 (SELECT id FROM storage_room WHERE name='Lahore Cold Room A') room,
 (SELECT id FROM product WHERE name='Milk') milk,
 (SELECT id FROM product WHERE name='Vaccines') vacc,
 (SELECT id FROM product WHERE name='Frozen meat') meat;

-- T1 fit rule: Milk (1..6C, 80..95) vs room 2..8C -> NOT fit (room max 8 > 6). Vaccines 2..8, 30..70 vs 80..95 humidity -> NOT fit.
-- Fresh fruit 0..10, 85..95 vs room 2..8, 80..95 -> humidity 80 < 85 -> NOT fit. Make a fitting product to prove the positive case.
INSERT INTO product(name,unit,min_temp_c,max_temp_c,min_humidity,max_humidity) VALUES ('Dairy-wide','kg',0,10,75,100);
CREATE TEMP TABLE fit AS
SELECT p.name,
 (rr.min_temp_c>=p.min_temp_c AND rr.max_temp_c<=p.max_temp_c AND rr.min_humidity>=p.min_humidity AND rr.max_humidity<=p.max_humidity) AS fits
FROM product p, storage_room r
JOIN location l ON l.id=r.location_id
JOIN LATERAL (SELECT * FROM room_requirement x WHERE x.room_id=r.id
   AND x.effective_from <= (now() AT TIME ZONE l.iana_timezone)::date ORDER BY x.effective_from DESC LIMIT 1) rr ON true
WHERE r.id=(SELECT room FROM ids);
DO $$ BEGIN
 IF (SELECT fits FROM fit WHERE name='Milk') THEN RAISE 'T1a Milk must not fit'; END IF;
 IF (SELECT fits FROM fit WHERE name='Vaccines') THEN RAISE 'T1b Vaccines must not fit'; END IF;
 IF NOT (SELECT fits FROM fit WHERE name='Dairy-wide') THEN RAISE 'T1c Dairy-wide must fit'; END IF;
END $$;

-- ledger: +100, -30, +20 at known dates
INSERT INTO stock_movement(room_id,product_id,quantity,direction,occurred_at,recorded_by,note)
SELECT (SELECT room FROM ids),(SELECT id FROM product WHERE name='Dairy-wide'),q,d,t::timestamptz,1,'t' FROM (VALUES
 (100,'In','2026-03-01'),(30,'Out','2026-03-05'),(20,'In','2026-03-08')) v(q,d,t);

-- T2 balance as-of
CREATE FUNCTION bal(asof timestamptz) RETURNS numeric LANGUAGE sql AS $$
 SELECT COALESCE(SUM(CASE direction WHEN 'In' THEN quantity ELSE -quantity END),0)
 FROM stock_movement WHERE room_id=(SELECT room FROM ids) AND product_id=(SELECT id FROM product WHERE name='Dairy-wide') AND occurred_at<=asof $$;
DO $$ BEGIN
 IF bal('2026-03-06') <> 70 THEN RAISE 'T2a expected 70 got %', bal('2026-03-06'); END IF;
 IF bal('2026-12-31') <> 90 THEN RAISE 'T2b expected 90'; END IF;
 IF bal('2026-02-01') <> 0  THEN RAISE 'T2c expected 0'; END IF;
END $$;

-- T3 append-only: UPDATE and DELETE are rejected
DO $$ BEGIN
 BEGIN UPDATE stock_movement SET quantity=1; RAISE 'T3a update was allowed'; EXCEPTION WHEN restrict_violation THEN NULL; END;
 BEGIN DELETE FROM stock_movement;           RAISE 'T3b delete was allowed'; EXCEPTION WHEN restrict_violation THEN NULL; END;
END $$;

-- T4 quantity must be > 0, direction restricted
DO $$ BEGIN
 BEGIN INSERT INTO stock_movement(room_id,product_id,quantity,direction,occurred_at,recorded_by) VALUES ((SELECT room FROM ids),1,0,'In',now(),1); RAISE 'T4a zero qty allowed'; EXCEPTION WHEN check_violation THEN NULL; END;
 BEGIN INSERT INTO stock_movement(room_id,product_id,quantity,direction,occurred_at,recorded_by) VALUES ((SELECT room FROM ids),1,5,'Sideways',now(),1); RAISE 'T4b bad direction allowed'; EXCEPTION WHEN check_violation THEN NULL; END;
END $$;

-- T5 requirement versioning: new row, old kept, lookup picks the right one by date; duplicate date rejected
INSERT INTO room_requirement(room_id,min_temp_c,max_temp_c,min_humidity,max_humidity,ambient_min_c,ambient_max_c,effective_from,created_by)
VALUES ((SELECT room FROM ids),3,6,80,95,-5,44,'2026-07-01',1);
DO $$ DECLARE v numeric; BEGIN
 SELECT max_temp_c INTO v FROM room_requirement WHERE room_id=(SELECT room FROM ids) AND effective_from<= DATE '2026-03-01' ORDER BY effective_from DESC LIMIT 1;
 IF v<>8 THEN RAISE 'T5a old version should apply in March, got %', v; END IF;
 SELECT max_temp_c INTO v FROM room_requirement WHERE room_id=(SELECT room FROM ids) AND effective_from<= DATE '2026-08-01' ORDER BY effective_from DESC LIMIT 1;
 IF v<>6 THEN RAISE 'T5b new version should apply in Aug'; END IF;
 IF (SELECT count(*) FROM room_requirement WHERE room_id=(SELECT room FROM ids))<>2 THEN RAISE 'T5c history lost'; END IF;
 BEGIN INSERT INTO room_requirement(room_id,min_temp_c,max_temp_c,min_humidity,max_humidity,ambient_min_c,ambient_max_c,effective_from)
   VALUES ((SELECT room FROM ids),3,6,80,95,-5,44,'2026-07-01'); RAISE 'T5d duplicate effective_from allowed'; EXCEPTION WHEN unique_violation THEN NULL; END;
 BEGIN INSERT INTO room_requirement(room_id,min_temp_c,max_temp_c,min_humidity,max_humidity,ambient_min_c,ambient_max_c,effective_from)
   VALUES ((SELECT room FROM ids),9,6,80,95,-5,44,'2026-09-01'); RAISE 'T5e min>=max allowed'; EXCEPTION WHEN check_violation THEN NULL; END;
END $$;

-- T6 out-of-band report for a NEW requirement (the "stored products no longer fit" warning)
-- New band 1..9C: stock of Dairy-wide (0..10,75..100) still fits; stock of Frozen... add a meat movement to prove a misfit is reported
INSERT INTO stock_movement(room_id,product_id,quantity,direction,occurred_at,recorded_by)
VALUES ((SELECT room FROM ids),(SELECT meat FROM ids),10,'In','2026-03-02',1); -- historic, only to test the report
DO $$ DECLARE n int; BEGIN
 SELECT count(*) INTO n FROM (
  SELECT p.id FROM stock_movement m JOIN product p ON p.id=m.product_id
  WHERE m.room_id=(SELECT room FROM ids)
  GROUP BY p.id,p.min_temp_c,p.max_temp_c,p.min_humidity,p.max_humidity
  HAVING SUM(CASE m.direction WHEN 'In' THEN m.quantity ELSE -m.quantity END) > 0
     AND NOT (1>=p.min_temp_c AND 9<=p.max_temp_c AND 80>=p.min_humidity AND 95<=p.max_humidity)) x;
 IF n<>1 THEN RAISE 'T6 expected exactly 1 misfit product (Frozen meat), got %', n; END IF;
END $$;

-- T7 advisory lock key works and is per room+product (two different keys do not block)
SELECT pg_advisory_xact_lock((SELECT room FROM ids),(SELECT milk FROM ids));
SELECT pg_advisory_xact_lock((SELECT room FROM ids),(SELECT vacc FROM ids));

-- T8 alert dedup partial unique index: 2nd live alert same room+rule+source rejected; allowed again after Resolved
INSERT INTO alert(room_id,rule_id,source_type,severity) VALUES ((SELECT room FROM ids),1,'Forecast','Warning');
DO $$ BEGIN
 BEGIN INSERT INTO alert(room_id,rule_id,source_type,severity) VALUES ((SELECT room FROM ids),1,'Forecast','Warning'); RAISE 'T8a duplicate live alert allowed'; EXCEPTION WHEN unique_violation THEN NULL; END;
 UPDATE alert SET state='Resolved',resolved_at=now();
 INSERT INTO alert(room_id,rule_id,source_type,severity) VALUES ((SELECT room FROM ids),1,'Forecast','Warning');
END $$;

-- T9 seed sanity
DO $$ BEGIN
 IF (SELECT count(*) FROM alert_rule)<>10 THEN RAISE 'T9a rules'; END IF;
 IF (SELECT count(*) FROM role)<>3 THEN RAISE 'T9b roles'; END IF;
 IF EXISTS (SELECT 1 FROM storage_room r WHERE NOT EXISTS (SELECT 1 FROM room_requirement q WHERE q.room_id=r.id)) THEN RAISE 'T9c room without requirement'; END IF;
END $$;
-- T10 running-balance rule (same SQL as StockMovementRepository.MinBalanceIfOutInsertedAsync)
-- ledger so far for Dairy-wide: +100 (1 Mar), -30 (5 Mar), +20 (8 Mar)
CREATE FUNCTION minbal(at timestamptz, qty numeric) RETURNS numeric LANGUAGE sql AS $$
 WITH ev AS (
   SELECT occurred_at, id, CASE direction WHEN 'In' THEN quantity ELSE -quantity END AS s
   FROM stock_movement WHERE room_id=(SELECT room FROM ids) AND product_id=(SELECT id FROM product WHERE name='Dairy-wide')
   UNION ALL SELECT at, 9223372036854775807, -qty),
 run AS (SELECT occurred_at, SUM(s) OVER (ORDER BY occurred_at, id) bal FROM ev)
 SELECT COALESCE(MIN(bal),0) FROM run WHERE occurred_at >= at $$;
DO $$ BEGIN
 IF minbal('2026-03-09',90) <> 0   THEN RAISE 'T10a removing everything now should leave 0, got %', minbal('2026-03-09',90); END IF;
 IF minbal('2026-03-09',91) >= 0   THEN RAISE 'T10b removing 91 of 90 must go negative'; END IF;
 -- back-dated: Out 75 at 2 Mar is fine today (100-75=25) but breaks 5 Mar (25-30=-5)
 IF minbal('2026-03-02',75) >= 0   THEN RAISE 'T10c back-dated Out must be caught at the later 5 Mar point'; END IF;
 IF minbal('2026-03-02',70) <> 0   THEN RAISE 'T10d Out 70 at 2 Mar leaves 0 on 5 Mar, got %', minbal('2026-03-02',70); END IF;
END $$;

-- T11 alert_event + snapshots exist and stale rules seeded
INSERT INTO alert(room_id,rule_id,source_type,severity,rule_version,rule_snapshot) VALUES ((SELECT room FROM ids),(SELECT id FROM alert_rule WHERE code='STALE_W'),'StaleData','Warning',1,'{"hours":6}');
INSERT INTO alert_event(alert_id,event_type) SELECT max(id),'Raised' FROM alert;
DO $$ BEGIN IF (SELECT count(*) FROM alert_rule WHERE condition='StaleData')<>2 THEN RAISE 'T11 stale rules'; END IF; END $$;
SELECT 'ALL SQL TESTS PASSED' AS result;
ROLLBACK;
