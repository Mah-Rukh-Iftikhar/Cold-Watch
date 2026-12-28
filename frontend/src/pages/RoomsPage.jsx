import { useState } from 'react';
import { api, list } from '../api/client';
import { useLoad, State, Table, Form } from '../ui';
import { get, opts, useRole, band, Crud } from './shared';

export function Rooms() {
  const locs = useLoad(() => get('/locations'));
  const [room, setRoom] = useState(null);

  return (
    <>
      <h1>Locations and rooms</h1>
      <Crud
        title="Locations"
        path="/locations"
        cols={['id', 'name', 'region', 'ianaTimezone']}
        fields={[
          ['name'],
          ['region'],
          ['ianaTimezone'],
          ['latitude', 'number'],
          ['longitude', 'number'],
        ]}
      />
      <State s={locs}>
        {d => (
          <Crud
            title="Rooms"
            path="/rooms"
            cols={['name', 'locationId', 'capacity', 'status']}
            fields={[
              ['name'],
              ['locationId', opts(list(d))],
              ['capacity', 'number'],
              ['status', ['Operational', 'Maintenance', 'Offline']],
            ]}
            extra={r => <button onClick={() => setRoom(r)}>Requirements</button>}
          />
        )}
      </State>
      {room && <Requirements key={room.id} room={room} onClose={() => setRoom(null)} />}
    </>
  );
}

function Requirements({ room, onClose }) {
  const path = `/rooms/${room.id}/requirements`;
  const s = useLoad(() => get(path));
  const [add, setAdd] = useState(false);
  const role = useRole();
  const f = [
    ['effectiveFrom', 'date'],
    ...band,
    ['ambientMinC', 'number'],
    ['ambientMaxC', 'number'],
  ];

  return (
    <aside>
      <button onClick={onClose}>Close</button>
      <h2>Requirement history: {room.name}</h2>
      {role !== 'Operator' && <button onClick={() => setAdd(true)}>Add version</button>}
      <State s={s}>{d => <Table rows={list(d)} cols={f.map(x => x[0])} />}</State>
      {add && (
        <Form
          title="New requirement version"
          fields={f}
          onClose={() => setAdd(false)}
          onSave={async v => {
            await api.post(path, v);
            s.reload();
          }}
        />
      )}
    </aside>
  );
}
