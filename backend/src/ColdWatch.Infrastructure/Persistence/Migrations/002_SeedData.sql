-- ColdWatch 002_SeedData.sql  (demo data only)
INSERT INTO role (id,name) VALUES (1,'Operator'),(2,'RegionalManager'),(3,'Admin');

-- password for all demo users: ChangeMe123!   (BCrypt, cost 11). CHANGE BEFORE ANY REAL USE.
INSERT INTO app_user (username,password_hash,role_id) VALUES
 ('admin',   '$2b$11$BbrBsgyEHhTIlEmZuvFsj.GMkJ0T2VjiQR9S7yKk26dIotxbdZVzy',3),
 ('manager', '$2b$11$BbrBsgyEHhTIlEmZuvFsj.GMkJ0T2VjiQR9S7yKk26dIotxbdZVzy',2),
 ('operator','$2b$11$BbrBsgyEHhTIlEmZuvFsj.GMkJ0T2VjiQR9S7yKk26dIotxbdZVzy',1);

INSERT INTO location (name,latitude,longitude,provider_key,iana_timezone,region) VALUES
 ('Lahore',     31.52040,74.35870,'31.5204,74.3587','Asia/Karachi','Punjab'),
 ('Faisalabad', 31.45000,73.13500,'31.45,73.135',   'Asia/Karachi','Punjab'),
 ('Multan',     30.19790,71.47250,'30.1979,71.4725','Asia/Karachi','Punjab'),
 ('Islamabad',  33.68440,73.04790,'33.6844,73.0479','Asia/Karachi','Federal'),
 ('Karachi',    24.86070,67.00110,'24.8607,67.0011','Asia/Karachi','Sindh'),
 ('Peshawar',   34.01500,71.52490,'34.015,71.5249', 'Asia/Karachi','KPK'),
 ('Quetta',     30.17980,66.99750,'30.1798,66.9975','Asia/Karachi','Balochistan');

INSERT INTO user_scope (user_id,location_id,region) VALUES
 ((SELECT id FROM app_user WHERE username='manager'),NULL,'Punjab'),
 ((SELECT id FROM app_user WHERE username='operator'),(SELECT id FROM location WHERE name='Lahore'),NULL);

INSERT INTO storage_room (name,location_id,capacity,capacity_unit,status)
SELECT v.n, l.id, v.c, 'kg', 'Operational'
FROM (VALUES ('Lahore Cold Room A','Lahore',20000),('Lahore Freezer B','Lahore',10000),
             ('Karachi Cold Room A','Karachi',15000),('Quetta Cold Room A','Quetta',8000)) v(n,loc,c)
JOIN location l ON l.name = v.loc;

-- room_id, tmin, tmax, hmin, hmax, ambient_min, ambient_max
INSERT INTO room_requirement (room_id,min_temp_c,max_temp_c,min_humidity,max_humidity,ambient_min_c,ambient_max_c,effective_from,created_by)
SELECT r.id, v.a, v.b, v.c, v.d, v.e, v.f, DATE '2026-01-01',
       (SELECT id FROM app_user WHERE username='admin')
FROM (VALUES ('Lahore Cold Room A',2,8,80,95,-5,45),
             ('Lahore Freezer B',-22,-16,70,90,-5,43),
             ('Karachi Cold Room A',2,8,80,95,5,42),
             ('Quetta Cold Room A',2,8,80,95,-15,40)) v(n,a,b,c,d,e,f)
JOIN storage_room r ON r.name = v.n;

INSERT INTO product (name,unit,min_temp_c,max_temp_c,min_humidity,max_humidity) VALUES
 ('Milk',        'litre', 1, 6, 80,95),
 ('Fresh fruit', 'kg',    0,10, 80,95),
 ('Potatoes',    'kg',    0,10, 80,95),
 ('Vaccines',    'dose',  2, 8, 30,70),
 ('Frozen meat', 'kg',  -25,-15,70,95);

INSERT INTO alert_rule (code,rule_name,condition,metric,operator,threshold_margin,sustained_hours,horizon_hours,severity) VALUES
 ('HEAT_W','High outdoor heat (warning)','Heat','Temperature','GreaterThanOrEqual',3,3,48,'Warning'),
 ('HEAT_C','High outdoor heat (critical)','Heat','Temperature','GreaterThanOrEqual',0,2,6,'Critical'),
 ('COLD_W','Low outdoor cold (warning)','Cold','Temperature','LessThanOrEqual',3,3,48,'Warning'),
 ('COLD_C','Low outdoor cold (critical)','Cold','Temperature','LessThanOrEqual',0,2,6,'Critical'),
 ('HUMID_HIGH_W','High outdoor humidity (warning)','HumidHigh','Humidity','GreaterThanOrEqual',10,3,48,'Warning'),
 ('HUMID_HIGH_C','High outdoor humidity (critical)','HumidHigh','Humidity','GreaterThanOrEqual',20,2,6,'Critical'),
 ('HUMID_LOW_W','Low outdoor humidity (warning)','HumidLow','Humidity','LessThanOrEqual',10,3,48,'Warning'),
 ('HUMID_LOW_C','Low outdoor humidity (critical)','HumidLow','Humidity','LessThanOrEqual',20,2,6,'Critical');
INSERT INTO alert_rule (code,rule_name,condition,threshold_margin,sustained_hours,horizon_hours,severity) VALUES
 ('STALE_W','Weather data stale (warning)','StaleData',0,6,6,'Warning'),
 ('STALE_C','Weather data stale (critical)','StaleData',0,24,24,'Critical');
