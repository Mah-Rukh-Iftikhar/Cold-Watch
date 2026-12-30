import { useState } from 'react';
import { api, list } from '../api/client';
import { useAuth } from '../context/AuthContext';
import { useLoad, State, Table, Form } from '../ui';
import { Crud, Hero, get } from './Crud';

const reqFields = [['effectiveFrom', 'date'], ['minTempC', 'number'], ['maxTempC', 'number'], ['minHumidity', 'number'], ['maxHumidity', 'number'], ['ambientMinC', 'number'], ['ambientMaxC', 'number']];

function Requirements({ room, onClose }) {
  const path = `/rooms/${room.id}/requirements`;
  const s = useLoad(() => get(path), [path]), [add, setAdd] = useState(false);
  const { role } = useAuth().user;
  return <div className="dialog"><div><button onClick={onClose}>Close</button><h2>Requirement history: {room.name}</h2>
    {role !== 'Operator' && <button onClick={() => setAdd(true)}>Add new version</button>}
    <State s={s}>{d => <Table rows={list(d)} cols={reqFields.map(f => f[0])} />}</State>
    {add && <Form title="New requirement version" fields={reqFields} onClose={() => setAdd(false)} onSave={async v => { await api.post(path, v); s.reload(); }} />}
  </div></div>;
}

export function Rooms() {
  const locations = useLoad(() => get('/locations'));
  const [room, setRoom] = useState(null);
  return <><Hero title="Rooms & requirements" text="Locations, storage rooms and the limits each room is rated for." icon="🚪" />
    <Crud title="Locations" path="/locations" onChange={locations.reload} canDelete={false} cols={['name', 'region', 'ianaTimezone']}
      fields={[['name'], ['region'], ['ianaTimezone'], ['latitude', 'number'], ['longitude', 'number']]} />
    <State s={locations}>{d => <Crud title="Rooms" path="/rooms" canDelete={false} cols={['name', 'locationId', 'capacity', 'capacityUnit', 'status']}
      names={{ locationId: Object.fromEntries(list(d).map(l => [l.id, l.name])) }}
      fields={[['name'], ['locationId', list(d).map(l => [l.id, l.name])], ['capacity', 'number'], ['capacityUnit'], ['status', ['Operational', 'Maintenance', 'Offline']]]}
      extra={r => <button onClick={() => setRoom(r)}>Requirements</button>} />}</State>
    {room && <Requirements key={room.id} room={room} onClose={() => setRoom(null)} />}
  </>;
}
