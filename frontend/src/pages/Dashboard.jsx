import { useState } from 'react';
import { api, list } from '../api/client';
import { useAuth } from '../context/AuthContext';
import { useLoad, State, Banner, show } from '../ui';
import { Hero, get } from './Crud';

const openCount = severity => get('/alerts', { severity, status: 'Open', pageSize: 1 }).then(d => d.totalCount);

const countBy = status => get('/alerts', { status, pageSize: 1 }).then(d => d.totalCount);

// simple bar chart: rows are [label, number]
function BarChart({ title, rows, unit = '' }) {
  const max = Math.max(1, ...rows.map(r => Math.abs(r[1])));
  return <div className="card">
    <h3 className="mb-2">{title}</h3>
    {rows.length ? rows.map(([label, value]) => <div key={label} className="flex items-center gap-2 py-1 text-sm">
      <span className="w-28 shrink-0 truncate">{label}</span>
      <div className="flex-1 h-4 rounded-full bg-[#d3c7ac]"><div className="h-4 rounded-full bg-[#2e5964]" style={{ width: `${Math.abs(value) / max * 100}%` }} /></div>
      <span className="w-14 text-right font-semibold">{value}{unit}</span>
    </div>) : <p>No data yet.</p>}
  </div>;
}

async function loadDashboard() {
  const statuses = ['Open', 'Acknowledged', 'Resolved'];
  const byStatus = await Promise.all(statuses.map(async x => [x, await countBy(x)]));
  const [critical, warning, rooms, locations] = await Promise.all([openCount('Critical'), openCount('Warning'), get('/rooms'), get('/locations')]);
  // one city failing must not break the whole page
  const cities = await Promise.all(list(locations).map(async l => {
    try { return { ...l, weather: await get(`/locations/${l.id}/weather`) }; }
    catch (e) { return { ...l, weather: {}, error: e.message }; }
  }));
  const kpis = [['Open critical alerts', critical], ['Open warning alerts', warning],
    ['Operational rooms', list(rooms).filter(r => r.status === 'Operational').length], ['Monitored cities', cities.length]];
  const roomChart = ['Operational', 'Maintenance', 'Offline'].map(x => [x, list(rooms).filter(r => r.status === x).length]);
  return { kpis, cities, byStatus, roomChart };
}

function CityCard({ city }) {
  const { latestObservation: now, lastFetchedAt, isStale } = city.weather;
  const minutes = lastFetchedAt ? Math.round((Date.now() - new Date(lastFetchedAt)) / 60000) : null;
  const stale = isStale || minutes === null || minutes > 120;
  return <div className="card">
    <h3>{city.name}</h3>
    <small>OUTDOOR WEATHER</small>
    <b>{now ? `${now.temperatureC} °C` : 'No data'}</b>
    {now && <span>Outdoor humidity {now.humidity}%</span>}
    <span>Last fetched: {lastFetchedAt ? `${show(lastFetchedAt)} (${minutes} min ago)` : 'never'}</span>
    {stale && <span className="Warning">⚠ Stale data</span>}
    {city.error && <span className="Warning">{city.error}</span>}
  </div>;
}

export function Dashboard() {
  const isAdmin = useAuth().user.role === 'Admin';
  const s = useLoad(loadDashboard);
  const [message, setMessage] = useState(''), [busy, setBusy] = useState(false), [error, setError] = useState('');
  const poll = async () => {
    setBusy(true); setMessage(''); setError('');
    try { await api.post('/weather/poll-now'); await s.reload(); setMessage('Weather poll finished.'); }
    catch (e) { setError(e.message); }
    setBusy(false);
  };
  return <>
    <Hero title="Weather risk overview" text="Outdoor weather risk for every monitored city." icon="⛅" />
    {isAdmin && <button onClick={poll} disabled={busy}>{busy ? 'Polling…' : 'Trigger Weather Poll Now'}</button>}
    {message && <p role="status">{message}</p>}
    <Banner text={error} onClose={() => setError('')} />
    <State s={s}>{d => <>
      <div className="cards">{d.kpis.map(([name, value]) => <div className="card" key={name}><b>{value}</b>{name}</div>)}</div>
      <h2>Charts</h2>
      <div className="grid gap-3 lg:grid-cols-3">
        <BarChart title="Outdoor temperature by city" unit=" °C" rows={d.cities.filter(c => c.weather.latestObservation).map(c => [c.name, c.weather.latestObservation.temperatureC])} />
        <BarChart title="Alerts by status" rows={d.byStatus} />
        <BarChart title="Rooms by status" rows={d.roomChart} />
      </div>
      <h2>Outdoor weather by city</h2>
      {d.cities.length ? <div className="cards">{d.cities.map(c => <CityCard key={c.id} city={c} />)}</div> : <p>No locations yet.</p>}
    </>}</State>
  </>;
}
