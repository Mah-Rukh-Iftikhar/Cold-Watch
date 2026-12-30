import { useState } from 'react';
import { api, list } from '../api/client';
import { useLoad, State, Table, Form, Badge, Banner } from '../ui';
import { Crud, Hero, get } from './Crud';

const band = ['minTempC', 'maxTempC', 'minHumidity', 'maxHumidity'];
const PAGE_SIZE = 5;

function RoomStock({ rooms, products }) {
  const [room, setRoom] = useState(rooms[0].id);
  const [asOf, setAsOf] = useState('');
  const [page, setPage] = useState(1);
  const [open, setOpen] = useState(false);
  const [notice, setNotice] = useState('');

  const future = asOf && new Date(asOf) > new Date();
  const s = useLoad(
    signal => get(`/rooms/${room}/stock`, { page, pageSize: PAGE_SIZE, ...(asOf ? { asOf: new Date(asOf).toISOString() } : {}) }, signal),
    [room, asOf, page]
  );
  const named = rows => rows.map(x => ({ ...x, product: products.find(p => p.id === x.productId)?.name ?? x.productName }));
  const currentRoom = rooms.find(r => r.id === Number(room));

  return (
    <section className="panel">
      <div className="panel-head">
        <div className="panel-title-wrap">
          <h2>Room stock ledger</h2>
          {currentRoom && <span className="count-pill">{currentRoom.capacity} {currentRoom.capacityUnit || 'kg'} capacity</span>}
        </div>
        <button type="button" className="btn-dark btn-sm" onClick={() => setOpen(true)}>
          + Record stock in / out
        </button>
      </div>

      <div className="stock-toolbar">
        <div className="stock-controls">
          <label>
            Room
            <select aria-label="Room" value={room} onChange={e => { setRoom(Number(e.target.value)); setPage(1); }}>
              {rooms.map(r => <option key={r.id} value={r.id}>{r.name}</option>)}
            </select>
          </label>
          <label>
            View stock as of
            <input
              type="datetime-local"
              max={new Date(Date.now() - new Date().getTimezoneOffset() * 60000).toISOString().slice(0, 16)}
              value={asOf}
              onChange={e => { setAsOf(e.target.value); setPage(1); }}
            />
          </label>
          {asOf && (
            <button type="button" className="btn-secondary btn-sm" onClick={() => { setAsOf(''); setPage(1); }}>
              Reset to live
            </button>
          )}
        </div>
      </div>

      <Banner text={notice} tone="success" onClose={() => setNotice('')} />

      {future ? (
        <Banner text="That date is in the future. Choose today or an earlier time." />
      ) : (
        <State s={s}>
          {d => {
            const balances = named(d.balances || []);
            const movements = named(list(d.movements));
            const total = d.movements?.totalCount ?? movements.length;
            const totalPages = Math.max(1, Math.ceil(total / PAGE_SIZE));
            const start = total ? (page - 1) * PAGE_SIZE + 1 : 0;
            const end = start ? Math.min(total, page * PAGE_SIZE) : 0;

            return (
              <div className="space-y-5">
                <div>
                  <h3 className="text-xs font-bold uppercase tracking-wide text-[#0d2229]/65 mb-2">Derived balances</h3>
                  {balances.length ? (
                    <div className="balance-grid">
                      {balances.map(b => (
                        <div className="balance-card" key={b.productId}>
                          <span className="text-xs font-semibold text-[#0d2229]/60">{b.product}</span>
                          <strong>{b.onHand} <span className="text-sm font-medium text-[#0d2229]/60">{b.unit}</span></strong>
                        </div>
                      ))}
                    </div>
                  ) : (
                    <div className="empty-state">No stock currently stored in this room.</div>
                  )}
                </div>

                <div>
                  <h3 className="text-xs font-bold uppercase tracking-wide text-[#0d2229]/65 mb-2">Movement history</h3>
                  <Table
                    rows={movements}
                    cols={['occurredAt', 'direction', 'product', 'quantity']}
                    render={{ direction: v => <Badge value={v} /> }}
                    emptyText="No movements recorded yet."
                  />
                  {total > 0 && (
                    <div className="pagination-bar">
                      <span>Showing {start}–{end} of {total}</span>
                      <div className="pagination-btns">
                        <button type="button" className="btn-secondary btn-sm" disabled={page <= 1} onClick={() => setPage(p => p - 1)}>
                          ← Previous
                        </button>
                        <span>Page {page} / {totalPages}</span>
                        <button type="button" className="btn-secondary btn-sm" disabled={page >= totalPages} onClick={() => setPage(p => p + 1)}>
                          Next →
                        </button>
                      </div>
                    </div>
                  )}
                </div>
              </div>
            );
          }}
        </State>
      )}

      {open && (
        <Form
          title="Record stock movement"
          fields={[
            ['productId', products.map(p => [p.id, `${p.name} (${p.unit})`])],
            ['direction', ['In', 'Out']],
            ['quantity', 'number']
          ]}
          onClose={() => setOpen(false)}
          onSave={async v => {
            await api.post('/stock-movements', { ...v, roomId: Number(room) });
            setNotice(`Stock ${v.direction} movement recorded.`);
            setPage(1);
            s.reload();
          }}
        />
      )}
    </section>
  );
}

export function Stock() {
  const base = useLoad(signal => Promise.all([get('/rooms', undefined, signal), get('/products', undefined, signal)]));
  const rooms = base.data ? list(base.data[0]) : [];
  const products = base.data ? list(base.data[1]) : [];
  const operational = rooms.filter(r => r.status === 'Operational').length;

  return (
    <>
      <Hero
        kicker="Inventory"
        title="Products & stock"
        text="Manage product storage bands and record append only stock movements with compatibility and capacity checks."
      />

      <section>
        <div className="flex items-center justify-between mb-3">
          <h2>Summary</h2>
          <span className="text-xs text-[#ece3d1]/60">Append only stock ledger</span>
        </div>
        <div className="kpi-grid">
          <div className="kpi-card info">
            <div className="kpi-top">
              <span className="kpi-label">Products</span>
              <span className="kpi-icon info" aria-hidden="true">▣</span>
            </div>
            <div className="kpi-bottom">
              <div className="kpi-value">{products.length}</div>
              <span className="kpi-hint">Catalog items</span>
            </div>
          </div>
          <div className="kpi-card safe">
            <div className="kpi-top">
              <span className="kpi-label">Operational rooms</span>
              <span className="kpi-icon safe" aria-hidden="true">✓</span>
            </div>
            <div className="kpi-bottom">
              <div className="kpi-value">{operational}</div>
              <span className="kpi-hint">Ready for stock in</span>
            </div>
          </div>
          <div className="kpi-card info">
            <div className="kpi-top">
              <span className="kpi-label">Total rooms</span>
              <span className="kpi-icon info" aria-hidden="true">▤</span>
            </div>
            <div className="kpi-bottom">
              <div className="kpi-value">{rooms.length}</div>
              <span className="kpi-hint">Tracked ledgers</span>
            </div>
          </div>
          <div className="kpi-card warning">
            <div className="kpi-top">
              <span className="kpi-label">Band rule</span>
              <span className="kpi-icon warning" aria-hidden="true">!</span>
            </div>
            <div className="kpi-bottom">
              <div className="kpi-value">422</div>
              <span className="kpi-hint">Mismatch / overdraw</span>
            </div>
          </div>
        </div>
      </section>

      <Crud
        title="Products"
        path="/products"
        onChange={base.reload}
        canDelete={false}
        cols={['name', 'unit', 'minTempC', 'maxTempC', 'minHumidity', 'maxHumidity']}
        render={{
          unit: v => <span className="range-pill">{v}</span>,
          minTempC: v => `${v}°C`,
          maxTempC: v => `${v}°C`,
          minHumidity: v => `${v}%`,
          maxHumidity: v => `${v}%`
        }}
        fields={[['name'], ['unit'], ...band.map(b => [b, 'number'])]}
      />

      <State s={base}>
        {([r, p]) => list(r).length && list(p).length
          ? <RoomStock rooms={list(r)} products={list(p)} />
          : <div className="panel"><div className="empty-state">Add at least one room and one product to record stock.</div></div>}
      </State>
    </>
  );
}
