import { useState } from 'react';
import { api, list } from '../api/client';
import { useAuth } from '../context/AuthContext';
import { useLoad, State, Table, Form, Badge, Dialog, Banner } from '../ui';
import { Crud, Hero, get } from './Crud';

const reqFields = [
  ['effectiveFrom', 'date'],
  ['minTempC', 'number'],
  ['maxTempC', 'number'],
  ['minHumidity', 'number'],
  ['maxHumidity', 'number'],
  ['ambientMinC', 'number'],
  ['ambientMaxC', 'number']
];

function Requirements({ room, onClose }) {
  const path = `/rooms/${room.id}/requirements`;
  const s = useLoad(signal => get(path, undefined, signal), [path]);
  const [add, setAdd] = useState(false);
  const [notice, setNotice] = useState('');
  const { role } = useAuth().user;

  return (
    <Dialog label={`Requirement history for ${room.name}`} onClose={onClose}>
      <header className="audit-head">
        <div>
          <small className="text-[#2e5964]">Append only versions</small>
          <h2>Requirement history: {room.name}</h2>
        </div>
        <div className="flex items-center gap-2">
          {role !== 'Operator' && (
            <button type="button" className="btn-dark btn-sm" onClick={() => setAdd(true)}>
              + Add new version
            </button>
          )}
          <button type="button" className="btn-secondary btn-sm" onClick={onClose}>Close</button>
        </div>
      </header>

      <Banner text={notice} tone="success" onClose={() => setNotice('')} />

      <State s={s}>
        {d => {
          const rows = list(d).map(x => ({
            ...x,
            indoorTemp: `${x.minTempC}°C to ${x.maxTempC}°C`,
            indoorHumidity: `${x.minHumidity}% to ${x.maxHumidity}%`,
            outdoorRange: `${x.ambientMinC}°C to ${x.ambientMaxC}°C`
          }));
          return (
            <Table
              rows={rows}
              cols={['effectiveFrom', 'indoorTemp', 'indoorHumidity', 'outdoorRange']}
              render={{
                indoorTemp: v => <span className="range-pill">{v}</span>,
                indoorHumidity: v => <span className="range-pill">{v}</span>,
                outdoorRange: v => <span className="range-pill">{v}</span>
              }}
              emptyText="No requirement versions yet."
            />
          );
        }}
      </State>

      {add && (
        <Form
          title="New requirement version"
          fields={reqFields}
          onClose={() => setAdd(false)}
          onSave={async v => {
            await api.post(path, v);
            setNotice('New requirement version saved.');
            s.reload();
          }}
        />
      )}
    </Dialog>
  );
}

export function Rooms() {
  const locations = useLoad(signal => get('/locations', undefined, signal));
  const roomsSummary = useLoad(signal => get('/rooms', undefined, signal));
  const [room, setRoom] = useState(null);

  const locList = list(locations.data);
  const roomList = list(roomsSummary.data);
  const operational = roomList.filter(r => r.status === 'Operational').length;
  const offlineOrMaint = roomList.length - operational;

  return (
    <>
      <Hero
        kicker="Facility conditions"
        title="Rooms & requirements"
        text="Manage monitored cities, cold storage rooms and append only temperature/humidity requirement versions."
      />

      <section>
        <div className="flex items-center justify-between mb-3">
          <h2>Summary</h2>
          <span className="text-xs text-[#ece3d1]/60">Live facility inventory</span>
        </div>
        <div className="kpi-grid">
          <div className="kpi-card info">
            <div className="kpi-top">
              <span className="kpi-label">Locations</span>
              <span className="kpi-icon info" aria-hidden="true">◎</span>
            </div>
            <div className="kpi-bottom">
              <div className="kpi-value">{locList.length}</div>
              <span className="kpi-hint">Monitored cities</span>
            </div>
          </div>
          <div className="kpi-card info">
            <div className="kpi-top">
              <span className="kpi-label">Total rooms</span>
              <span className="kpi-icon info" aria-hidden="true">▤</span>
            </div>
            <div className="kpi-bottom">
              <div className="kpi-value">{roomList.length}</div>
              <span className="kpi-hint">Configured units</span>
            </div>
          </div>
          <div className="kpi-card safe">
            <div className="kpi-top">
              <span className="kpi-label">Operational</span>
              <span className="kpi-icon safe" aria-hidden="true">✓</span>
            </div>
            <div className="kpi-bottom">
              <div className="kpi-value">{operational}</div>
              <span className="kpi-hint">Active cold rooms</span>
            </div>
          </div>
          <div className="kpi-card warning">
            <div className="kpi-top">
              <span className="kpi-label">Maintenance / Offline</span>
              <span className="kpi-icon warning" aria-hidden="true">▲</span>
            </div>
            <div className="kpi-bottom">
              <div className="kpi-value">{offlineOrMaint}</div>
              <span className="kpi-hint">Stock in blocked</span>
            </div>
          </div>
        </div>
      </section>

      <div className="admin-split">
        <State s={locations}>
          {d => (
            <Crud
              title="Rooms"
              path="/rooms"
              onChange={roomsSummary.reload}
              canDelete={false}
              cols={['name', 'locationId', 'capacity', 'status']}
              render={{
                capacity: (v, r) => <span className="range-pill">{v} {r.capacityUnit || 'kg'}</span>,
                status: v => <Badge value={v} />
              }}
              names={{ locationId: Object.fromEntries(list(d).map(l => [l.id, l.name])) }}
              fields={[
                ['name'],
                ['locationId', list(d).map(l => [l.id, l.name])],
                ['capacity', 'number'],
                ['capacityUnit'],
                ['status', ['Operational', 'Maintenance', 'Offline']]
              ]}
              extra={r => (
                <button type="button" className="btn-sm" onClick={() => setRoom(r)}>
                  Requirements
                </button>
              )}
            />
          )}
        </State>

        <Crud
          title="Locations"
          path="/locations"
          onChange={locations.reload}
          canDelete={false}
          cols={['name', 'region', 'ianaTimezone']}
          render={{
            ianaTimezone: v => <span className="range-pill">{v}</span>
          }}
          fields={[['name'], ['region'], ['ianaTimezone'], ['latitude', 'number'], ['longitude', 'number']]}
        />
      </div>

      {room && <Requirements key={room.id} room={room} onClose={() => setRoom(null)} />}
    </>
  );
}
