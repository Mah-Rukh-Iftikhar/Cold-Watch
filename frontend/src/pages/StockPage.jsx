import { useState } from 'react';
import { api, list } from '../api/client';
import { useLoad, State, Table, Form } from '../ui';
import { get, opts, band, Crud } from './shared';

export function Stock() {
  const base = useLoad(() => Promise.all([get('/rooms'), get('/products')]));

  return (
    <>
      <h1>Products and stock</h1>
      <Crud
        title="Products"
        path="/products"
        cols={['name', 'unit', ...band.map(b => b[0])]}
        fields={[['name'], ['unit'], ...band]}
      />
      <State s={base}>
        {([r, p]) =>
          list(r).length ? <RoomStock rooms={list(r)} products={list(p)} /> : <p>No rooms yet.</p>
        }
      </State>
    </>
  );
}

function RoomStock({ rooms, products }) {
  const [room, setRoom] = useState(rooms[0].id);
  const [asOf, setAsOf] = useState('');
  const [open, setOpen] = useState(false);

  const s = useLoad(
    () => get(`/rooms/${room}/stock`, asOf ? { asOf: new Date(asOf).toISOString() } : {}),
    [room, asOf]
  );

  const named = rows =>
    rows.map(x => ({
      ...x,
      product: products.find(p => p.id === x.productId)?.name ?? x.productName,
    }));

  return (
    <section>
      <h2>Room stock</h2>
      <select value={room} onChange={e => setRoom(+e.target.value)}>
        {rooms.map(r => (
          <option key={r.id} value={r.id}>
            {r.name}
          </option>
        ))}
      </select>
      <label>
        View stock as of{' '}
        <input type="datetime-local" value={asOf} onChange={e => setAsOf(e.target.value)} />
      </label>
      <button onClick={() => setOpen(true)}>Record stock in or out</button>
      <State s={s}>
        {d => (
          <>
            <h3>Balance</h3>
            <Table rows={named(d.balances || [])} cols={['product', 'quantity']} />
            <h3>Movements</h3>
            <Table rows={named(d.movements || [])} cols={['occurredAt', 'direction', 'product', 'quantity']} />
          </>
        )}
      </State>
      {open && (
        <Form
          title="Record stock"
          fields={[
            ['productId', opts(products)],
            ['direction', ['In', 'Out']],
            ['quantity', 'number'],
          ]}
          onClose={() => setOpen(false)}
          onSave={async v => {
            await api.post('/stock-movements', { ...v, roomId: room });
            s.reload();
          }}
        />
      )}
    </section>
  );
}
