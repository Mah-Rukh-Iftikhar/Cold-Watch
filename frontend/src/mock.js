// Demo backend: auth, rooms and stock
// Demo data lives in memory, so refreshing the page resets it
const now = () => new Date().toISOString();
function alert(id, severity, message, kind, temperatureC, stillOutOfRange) {
  const at = now();
  return {
    id, severity, state: 'Open', roomId: 1, message, raisedAt: at, updatedAt: at, stillOutOfRange,
    triggeringReading: { kind, temperatureC, appliesAt: at },
    ruleSnapshot: { rule: severity === 'Critical' ? 'HEAT_C' : 'HEAT_W', roomRatingC: 45 },
    acknowledgement: null
  };
}
let added = false;

const db = {
  locations: [
    { id: 1, name: 'Lahore', region: 'Punjab', ianaTimezone: 'Asia/Karachi', latitude: 31.55, longitude: 74.34 },
    { id: 2, name: 'Karachi', region: 'Sindh', ianaTimezone: 'Asia/Karachi', latitude: 24.86, longitude: 67.01 }
  ],
  rooms: [
    { id: 1, locationId: 1, name: 'Room A', capacity: 500, capacityUnit: 'kg', status: 'Operational' }
  ],
  products: [
    { id: 1, name: 'Potatoes', unit: 'kg', minTempC: 3, maxTempC: 10, minHumidity: 80, maxHumidity: 98 }
  ],
  requirements: [
    { id: 1, roomId: 1, effectiveFrom: '2026-01-01', minTempC: 4, maxTempC: 8, minHumidity: 85, maxHumidity: 95, ambientMinC: -5, ambientMaxC: 45 }
  ],
  movements: [],
  alerts: [
    alert(1, 'Critical', 'Outdoor temperature is at the room cooling rating', 'Observation', 46, true),
    alert(2, 'Warning', 'Outdoor forecast is close to the room cooling rating', 'Forecast', 43, false)
  ],
  'alert-rules': [
    {
      ruleId: 1,
      code: 'HEAT_W',
      ruleName: 'Heat warning',
      version: 1,
      condition: 'Heat',
      metric: 'Temperature',
      operator: 'GreaterThanOrEqual',
      thresholdMargin: -3,
      sustainedHours: 1,
      horizonHours: 24,
      evaluationSource: 'Both',
      severity: 'Warning',
      isActive: true
    },
    {
      ruleId: 2,
      code: 'HEAT_C',
      ruleName: 'Heat critical',
      version: 1,
      condition: 'Heat',
      metric: 'Temperature',
      operator: 'GreaterThanOrEqual',
      thresholdMargin: 0,
      sustainedHours: 1,
      horizonHours: 24,
      evaluationSource: 'Both',
      severity: 'Critical',
      isActive: true
    }
  ],
  users: [
    { id: 1, username: 'admin', role: 'Admin' },
    { id: 2, username: 'operator', role: 'Operator' }
  ],
};

const ago = minutes => new Date(Date.now() - minutes * 60000).toISOString();
const weather = {
  1: { latestObservation: { temperatureC: 41, humidity: 32 }, lastFetchedAt: ago(10), isStale: false },
  2: { latestObservation: { temperatureC: 33, humidity: 70 }, lastFetchedAt: ago(180), isStale: true },
};

export async function mock(c) {
  const [a] = c.url.split('?')[0].split('/').filter(Boolean);
  const body = c.data ? JSON.parse(c.data) : {};
  const q = c.params || {};
  const ok = data => ({ data, status: 200, headers: {}, config: c });

  if (a === 'auth') {
    const role = ['Admin', 'Operator', 'RegionalManager'].find(
      r => r.toLowerCase() === body.username?.trim().toLowerCase()
    ) || 'Operator';
    const payload = {
      sub: '1',
      role,
      exp: Math.floor(Date.now() / 1000) + 1800,
    };
    return ok({ token: 'x.' + btoa(JSON.stringify(payload)) + '.x' });
  }

  const fail = (status, detail) => Promise.reject(Object.assign(new Error(detail), { config: c, response: { status, data: { detail } } }));
  const [, rawId, sub] = c.url.split('?')[0].split('/').filter(Boolean);
  const id = rawId !== undefined ? Number(rawId) : undefined;
  const newId = () => Date.now();
  const balance = (roomId, productId, moves) => moves.filter(m => m.roomId === roomId && m.productId === productId)
    .reduce((t, m) => t + (m.direction === 'In' ? m.quantity : -m.quantity), 0);

  if (sub === 'weather') return ok(weather[id] || {});
  if (a === 'weather') {
    db.locations.forEach(l => {
      const old = weather[l.id]?.latestObservation || { temperatureC: 30, humidity: 50 };
      weather[l.id] = { latestObservation: old, lastFetchedAt: ago(0), isStale: false };
    });
    return ok({});
  }
  if (a === 'alerts') {
    const row = db.alerts.find(x => x.id === id);
    if (sub) {
      if (sub === 'resolve' && row.stillOutOfRange && !body.overrideReason) return fail(422, 'The latest reading is still out of range.');
      const at = now();
      row.state = sub === 'acknowledge' ? 'Acknowledged' : 'Resolved';
      row.updatedAt = at;
      if (sub === 'acknowledge') row.acknowledgement = { by: 'demo user', at, note: body.note };
      else row.resolution = { at, overrideReason: body.overrideReason };
      return ok(row);
    }
    if (id) return ok(row);
    if (q.updatedSince && !added) { added = true; db.alerts.unshift(alert(3, 'Warning', 'New: heavy heat forecast for tomorrow', 'Forecast', 44, false)); }
    const items = db.alerts.filter(x => (!q.severity || x.severity === q.severity) && (!q.status || x.state === q.status)
      && (!q.roomId || x.roomId === Number(q.roomId)) && (!q.locationId || db.rooms.find(r => r.id === x.roomId)?.locationId === Number(q.locationId))
      && (!q.from || x.raisedAt >= q.from) && (!q.to || x.raisedAt <= q.to) && (!q.updatedSince || x.updatedAt >= q.updatedSince));
    const size = q.pageSize || 20, start = ((q.page || 1) - 1) * size;
    return ok({ items: items.slice(start, start + size).map(x => ({ ...x })), totalCount: items.length });
  }
  if (sub === 'requirements') {
    if (c.method === 'post') db.requirements.unshift({ ...body, id: newId(), roomId: id });
    return ok(db.requirements.filter(x => x.roomId === id));
  }
  if (sub === 'stock') {
    const asOf = q.asOf || now();
    const page = Math.max(1, +(q.page || 1));
    const pageSize = Math.min(200, Math.max(1, +(q.pageSize || 50)));
    const allMovements = db.movements
      .filter(m => m.roomId === id && (!q.asOf || m.occurredAt <= q.asOf))
      .sort((x, y) => (y.occurredAt || '').localeCompare(x.occurredAt || ''));
    const balances = [...new Set(allMovements.map(m => m.productId))]
      .map(productId => {
        const product = db.products.find(p => p.id === productId);
        return {
          productId,
          productName: product?.name || '',
          unit: product?.unit || '',
          onHand: balance(id, productId, allMovements)
        };
      })
      .filter(b => b.onHand !== 0);
    const offset = (page - 1) * pageSize;
    return ok({
      roomId: id,
      asOf,
      balances,
      movements: { items: allMovements.slice(offset, offset + pageSize), page, pageSize, totalCount: allMovements.length }
    });
  }
  if (a === 'stock-movements') {
    const roomId = Number(body.roomId);
    const productId = Number(body.productId);
    const { direction, quantity } = body;
    if (quantity <= 0) return fail(422, 'Quantity must be greater than zero.');
    if (direction === 'Out' && quantity > balance(roomId, productId, db.movements)) return fail(422, 'Insufficient stock in this room.');
    if (direction === 'In') {
      const room = db.rooms.find(x => x.id === roomId);
      const p = db.products.find(x => x.id === productId);
      if (room && room.status !== 'Operational') return fail(422, `Room '${room.name}' is ${room.status}.`);
      const today = now().slice(0, 10);
      const r = db.requirements.filter(x => x.roomId === roomId && x.effectiveFrom <= today)
        .sort((x, y) => y.effectiveFrom.localeCompare(x.effectiveFrom))[0];
      if (!r) return fail(422, 'This room has no requirement yet.');
      if (r.minTempC < p.minTempC || r.maxTempC > p.maxTempC || r.minHumidity < p.minHumidity || r.maxHumidity > p.maxHumidity)
        return fail(422, 'This product is not compatible with the room conditions.');
      if (room && p && room.capacityUnit && p.unit && room.capacityUnit.toLowerCase() !== p.unit.toLowerCase())
        return fail(422, `Unit mismatch: product uses '${p.unit}', room capacity uses '${room.capacityUnit}'.`);
    }
    db.movements.push({ ...body, roomId, productId, id: newId(), occurredAt: now() });
    return ok({});
  }
  const rows = a === 'requirements' || a === 'movements' ? null : db[a];
  if (!rows) return fail(404, `Mock route /${a} is added in a later branch.`);
  if (a === 'rooms' && (c.method === 'post' || c.method === 'put') && !(body.capacity > 0)) return fail(422, 'Capacity must be greater than zero.');
  const key = a === 'alert-rules' ? 'ruleId' : 'id';
  if (c.method === 'post') { const { password, ...safe } = body; rows.push({ ...safe, [key]: newId() }); }
  if (c.method === 'put') Object.assign(rows.find(x => x[key] === id), body);
  if (c.method === 'delete') {
    if (a === 'locations' && db.rooms.some(r => r.locationId === id && !r.isDeleted)) return fail(409, 'Delete the rooms in this location first.');
    if (a === 'rooms' && db.movements.some(m => m.roomId === id)) return fail(409, 'This room has stock history and cannot be deleted.');
    if (a === 'products' && db.movements.some(m => m.productId === id)) return fail(409, 'This product has stock history and cannot be deleted.');
    rows.find(x => x[key] === id).isDeleted = true;
  }
  const visible = rows.filter(x => !x.isDeleted && (a !== 'alert-rules' || q.includeInactive === true || q.includeInactive === 'true' || x.isActive));
  return ok(visible);
}
