import { useState } from 'react';
import { api, list } from '../api/client';
import { useLoad, State, Table, Form } from '../ui';
import { Crud, Hero, get } from './Crud';

const band = ['minTempC', 'maxTempC', 'minHumidity', 'maxHumidity'];

function RoomStock({ rooms, products }) {
  const [room, setRoom] = useState(rooms[0].id), [asOf, setAsOf] = useState(''), [open, setOpen] = useState(false);
  const future = asOf && new Date(asOf) > new Date();
  const s = useLoad(() => get(`/rooms/${room}/stock`, asOf ? { asOf: new Date(asOf).toISOString() } : {}), [room, asOf]);
  const named = rows => rows.map(x => ({ ...x, product: products.find(p => p.id === x.productId)?.name ?? x.productName }));
  return <section><h2>Room stock</h2>
    <select aria-label="Room" value={room} onChange={e => setRoom(Number(e.target.value))}>{rooms.map(r => <option key={r.id} value={r.id}>{r.name}</option>)}</select>
    <button onClick={() => setOpen(true)}>Record stock in or out</button>
    <label>View stock as of <input type="datetime-local" max={new Date(Date.now() - new Date().getTimezoneOffset() * 60000).toISOString().slice(0, 16)} value={asOf} onChange={e => setAsOf(e.target.value)} /></label>
    {future ? <p role="alert" className="banner">That date is in the future. Choose today or an earlier time.</p> : <State s={s}>{d => <><h3>Balance</h3><Table rows={named(d.balances || [])} cols={['product', 'unit', 'onHand']} />
      <h3>Movements</h3><Table rows={named(list(d.movements))} cols={['occurredAt', 'direction', 'product', 'quantity']} /></>}</State>}
    {open && <Form title="Record stock" fields={[['productId', products.map(p => [p.id, p.name])], ['direction', ['In', 'Out']], ['quantity', 'number']]}
      onClose={() => setOpen(false)} onSave={async v => { await api.post('/stock-movements', { ...v, roomId: Number(room) }); s.reload(); }} />}
  </section>;
}

export function Stock() {
  const base = useLoad(() => Promise.all([get('/rooms'), get('/products')]));
  return <><Hero title="Products & stock" text="Product catalogue and the stock ledger for each room." icon="📦" />
    <Crud title="Products" path="/products" onChange={base.reload} canDelete={false} cols={['name', 'unit', ...band]}
      fields={[['name'], ['unit'], ...band.map(b => [b, 'number'])]} />
    <State s={base}>{([r, p]) => list(r).length && list(p).length
      ? <RoomStock rooms={list(r)} products={list(p)} />
      : <p>Add at least one room and one product to record stock.</p>}</State>
  </>;
}
