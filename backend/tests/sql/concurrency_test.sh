#!/usr/bin/env bash
# Proves why StockService wraps pg_advisory_xact_lock + balance check + insert
# in ONE transaction.
#   100 in stock; two clerks each try to remove 80 concurrently.
#   A) No shared lock/transaction -> both succeed -> balance = -60 (BUG)
#   B) pg_advisory_xact_lock in one transaction -> one succeeds -> balance = 20
#
# WARNING: Inserts permanent product and stock_movement rows with no cleanup.
# Because stock_movement is append-only (trigger blocks UPDATE/DELETE), run this
# script ONLY against a throwaway or CI database, never a shared dev database.
#
# Usage:
#   bash backend/tests/sql/concurrency_test.sh "-h localhost -p 5432 -U postgres -d coldwatch_db"
set -euo pipefail

if [ $# -lt 1 ]; then
  echo "Usage: $0 \"-h localhost -p 5432 -U postgres -d coldwatch_db\"" >&2
  exit 1
fi

PSQL="psql $1 -q -t -A -v ON_ERROR_STOP=1"
TAG="conc_$(date +%s)_$$"
PA_NAME="${TAG}_A"
PB_NAME="${TAG}_B"

ADMIN_ID=$($PSQL -c "SELECT id FROM app_user WHERE username='admin' LIMIT 1")
if [ -z "$ADMIN_ID" ]; then
  echo "ERROR: could not find app_user with username='admin'." >&2
  exit 1
fi

ROOM=$($PSQL -c "SELECT id FROM storage_room WHERE name='Lahore Cold Room A' LIMIT 1")
if [ -z "$ROOM" ]; then
  echo "ERROR: could not find 'Lahore Cold Room A'." >&2
  exit 1
fi

$PSQL -c "INSERT INTO product(name,unit,min_temp_c,max_temp_c,min_humidity,max_humidity)
          VALUES ('$PA_NAME','kg',0,10,0,100),('$PB_NAME','kg',0,10,0,100)
          ON CONFLICT (name) DO NOTHING"

PA=$($PSQL -c "SELECT id FROM product WHERE name='$PA_NAME'")
PB=$($PSQL -c "SELECT id FROM product WHERE name='$PB_NAME'")

$PSQL -c "INSERT INTO stock_movement(room_id,product_id,quantity,direction,occurred_at,recorded_by)
          VALUES ($ROOM,$PA,100,'In',now()-interval '1 day',$ADMIN_ID)"
$PSQL -c "INSERT INTO stock_movement(room_id,product_id,quantity,direction,occurred_at,recorded_by)
          VALUES ($ROOM,$PB,100,'In',now()-interval '1 day',$ADMIN_ID)"

bal() {
  $PSQL -c "SELECT COALESCE(SUM(CASE direction WHEN 'In' THEN quantity ELSE -quantity END),0)
            FROM stock_movement WHERE room_id=$ROOM AND product_id=$1"
}

# A) UNSAFE: check and insert on separate statements, no lock
unsafe() {
  $PSQL <<SQL
DO \$\$ DECLARE b numeric; BEGIN
  SELECT SUM(CASE direction WHEN 'In' THEN quantity ELSE -quantity END)
    INTO b FROM stock_movement WHERE room_id=$ROOM AND product_id=$PA;
  IF b >= 80 THEN
    PERFORM pg_sleep(1);
    INSERT INTO stock_movement(room_id,product_id,quantity,direction,occurred_at,recorded_by)
    VALUES ($ROOM,$PA,80,'Out',now(),$ADMIN_ID);
  END IF;
END \$\$;
SQL
}
unsafe & unsafe & wait
FINAL_A=$(bal "$PA")
echo "A) without lock: final balance = $FINAL_A   (expect -60, negative = overdrawn)"

# B) SAFE: lock + check + insert in one transaction
safe() {
  $PSQL <<SQL
BEGIN;
SELECT pg_advisory_xact_lock($ROOM,$PB);
DO \$\$ DECLARE b numeric; BEGIN
  SELECT SUM(CASE direction WHEN 'In' THEN quantity ELSE -quantity END)
    INTO b FROM stock_movement WHERE room_id=$ROOM AND product_id=$PB;
  IF b >= 80 THEN
    PERFORM pg_sleep(1);
    INSERT INTO stock_movement(room_id,product_id,quantity,direction,occurred_at,recorded_by)
    VALUES ($ROOM,$PB,80,'Out',now(),$ADMIN_ID);
  END IF;
END \$\$;
COMMIT;
SQL
}
safe & safe & wait
FINAL_B=$(bal "$PB")
echo "B) with lock:    final balance = $FINAL_B   (must be 20)"

[ "$(awk -v x="$FINAL_B" 'BEGIN { print (x == 20) ? 1 : 0 }')" = "1" ] \
  && echo "CONCURRENCY TEST PASSED" \
  || { echo "CONCURRENCY TEST FAILED (got $FINAL_B)"; exit 1; }