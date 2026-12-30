const now = () => new Date().toISOString();
const db = {
  locations: [{id:1,name:'Lahore',latitude:31.55,longitude:74.34,ianaTimezone:'Asia/Karachi',region:'Punjab'}],
  rooms: [{id:1,locationId:1,name:'Room A',capacity:500,capacityUnit:'kg',status:'Operational'}],
  products: [{id:1,name:'Potatoes',unit:'kg',minTempC:3,maxTempC:8,minHumidity:85,maxHumidity:95}],
  alerts: [{id:1,roomId:1,severity:'Critical',state:'Open',raisedAt:now(),message:'Outdoor forecast exceeds room cooling rating', updatedAt:now(), triggeringWeatherReading:{kind:'Forecast',temperatureC:46,appliesAt:now()}, ruleThresholdSnapshot:{rule:'HEAT_C',threshold:0}, acknowledgements:[]}],
  'alert-rules': [{id:1,name:'HEAT_C',threshold:0,severity:'Critical',isActive:true}],
  users: [], requirements: [], movements: []
};
export async function mock(c) {
  const [a,id,sub] = c.url.split('?')[0].split('/').filter(Boolean);
  const body = c.data ? JSON.parse(c.data) : {}, q = c.params || {};
  const ok = data => ({ data, status:200, headers:{}, config:c });
  if (a === 'auth') return ok({ token: 'x.' + btoa(JSON.stringify({role: ['Admin','Operator','RegionalManager'].find(r => r.toLowerCase() === body.username?.toLowerCase()) || 'Operator'})) + '.x' });
  if (a === 'weather') return ok({});
  if (sub === 'weather') return ok({latestObservation:{temperatureC:41,humidity:30},lastFetchedAt:now(),isStale:false});
  if (sub === 'requirements') { if (c.method === 'post') db.requirements.push({...body,roomId:+id}); return ok(db.requirements.filter(x => x.roomId === +id)); }
  if (sub === 'stock') {
    const asOf = q.asOf || now();
    const page = Math.max(1, +(q.page || 1));
    const pageSize = Math.min(200, Math.max(1, +(q.pageSize || 50)));
    const allMovements = db.movements
      .filter(m => m.roomId == id && (!q.asOf || m.occurredAt <= q.asOf))
      .sort((x, y) => (y.occurredAt || '').localeCompare(x.occurredAt || ''));
    const sum = {};
    allMovements.forEach(m => sum[m.productId] = (sum[m.productId] || 0) + (m.direction === 'In' ? 1 : -1) * m.quantity);
    const balances = Object.entries(sum)
      .filter(([, onHand]) => onHand !== 0)
      .map(([productId, onHand]) => {
        const product = db.products.find(p => p.id === +productId);
        return { productId: +productId, productName: product?.name || '', unit: product?.unit || '', onHand };
      });
    const offset = (page - 1) * pageSize;
    return ok({
      roomId: +id,
      asOf,
      balances,
      movements: { items: allMovements.slice(offset, offset + pageSize), page, pageSize, totalCount: allMovements.length }
    });
  }
  if (a === 'stock-movements') { db.movements.push({...body,id:Date.now(),occurredAt:now()}); return ok({}); }
  const rows = db[a], row = rows.find(x => x.id === +id);
  if (sub) { row.state = sub === 'acknowledge' ? 'Acknowledged' : 'Resolved'; row.updatedAt = now(); if (sub === 'acknowledge') row.acknowledgements = [{by:'demo user',at:now(),note:body.note}]; else row.overrideReason = body.overrideReason; return ok(row); }
  if (c.method === 'post') rows.push({...body,id:Date.now()});
  if (c.method === 'put') Object.assign(row, body);
  if (id) return ok(row);
  const items = rows.filter(x => (!q.severity || x.severity === q.severity) && (!q.status || x.state === q.status) && (!q.roomId || x.roomId == q.roomId) && (!q.updatedSince || x.updatedAt >= q.updatedSince) && (!q.from || x.raisedAt >= q.from) && (!q.to || x.raisedAt <= q.to) && (!q.locationId || db.rooms.find(r => r.id == x.roomId)?.locationId == q.locationId));
  return ok(a === 'alerts' ? {items,totalCount:items.length} : items);
}
