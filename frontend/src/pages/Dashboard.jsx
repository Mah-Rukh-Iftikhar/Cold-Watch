import { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { api, list } from '../api/client';
import { useAuth } from '../context/AuthContext';
import { useLoad, State, Banner, Badge, Table, show } from '../ui';
import { Hero, get } from './Crud';

const openCount = (severity, signal) => get('/alerts', { severity, status: 'Open', pageSize: 1 }, signal).then(d => d.totalCount);
const countBy = (status, signal) => get('/alerts', { status, pageSize: 1 }, signal).then(d => d.totalCount);

function BarChart({ title, rows, unit = '' }) {
  const values = rows.map(r => r[1]);
  const min = Math.min(0, ...values);
  const max = Math.max(0, ...values);
  const span = Math.max(1, max - min);
  const zeroPct = (-min / span) * 100;

  return (
    <div className="chart-card">
      <h3>{title}</h3>
      {rows.length ? rows.map(([label, value]) => {
        const width = (Math.abs(value) / span) * 100;
        const left = value < 0 ? zeroPct - width : zeroPct;
        const color = value < 0 ? 'bg-[#4f8089]' : 'bg-[#2e5964]';
        return (
          <div key={label} className="bar-row" title={`${label}: ${value}${unit}`}>
            <span className="bar-label">{label}</span>
            <div className="bar-track">
              <div className={`bar-fill ${color}`} style={{ left: `${left}%`, width: `${width}%` }} />
            </div>
            <span className="bar-value">{value}{unit}</span>
          </div>
        );
      }) : <div className="empty-state">No data yet.</div>}
    </div>
  );
}

const PAGE_SIZE = 5;

function Pager({ page, total, pageSize = PAGE_SIZE, onChange }) {
  const start = total ? (page - 1) * pageSize + 1 : 0;
  const end = start ? Math.min(total, page * pageSize) : 0;
  const totalPages = Math.max(1, Math.ceil(total / pageSize));
  return (
    <div className="pagination-bar">
      <span>Showing {start}–{end} of {total}</span>
      <div className="pagination-btns">
        <button type="button" className="btn-secondary btn-sm" disabled={page <= 1} onClick={() => onChange(page - 1)}>
          ← Previous
        </button>
        <span>Page {page} / {totalPages}</span>
        <button type="button" className="btn-secondary btn-sm" disabled={page >= totalPages} onClick={() => onChange(page + 1)}>
          Next →
        </button>
      </div>
    </div>
  );
}

async function loadDashboard(signal, alertPage = 1) {
  const statuses = ['Open', 'Acknowledged', 'Resolved'];
  const byStatus = await Promise.all(statuses.map(async x => [x, await countBy(x, signal)]));
  const [critical, warning, roomsRes, locationsRes, recentRes] = await Promise.all([
    openCount('Critical', signal),
    openCount('Warning', signal),
    get('/rooms', undefined, signal),
    get('/locations', undefined, signal),
    get('/alerts', { page: alertPage, pageSize: PAGE_SIZE }, signal)
  ]);

  const rooms = list(roomsRes);
  const locations = list(locationsRes);
  const recentAlerts = list(recentRes);
  const alertTotal = recentRes?.totalCount ?? recentAlerts.length;
  const locationNames = Object.fromEntries(locations.map(l => [l.id, l.name]));

  const cities = await Promise.all(locations.map(async l => {
    try { return { ...l, weather: await get(`/locations/${l.id}/weather`, undefined, signal) }; }
    catch (e) { if (signal?.aborted) throw e; return { ...l, weather: {}, error: e.message }; }
  }));

  const kpis = [
    { label: 'Open critical alerts', value: critical, tone: 'critical', icon: '!', to: '/alerts', hint: 'Review critical alerts →' },
    { label: 'Open warning alerts', value: warning, tone: 'warning', icon: '▲', to: '/alerts', hint: 'Review warnings →' },
    { label: 'Operational rooms', value: rooms.filter(r => r.status === 'Operational').length, tone: 'safe', icon: '✓', to: '/rooms', hint: 'View cold rooms →' },
    { label: 'Monitored cities', value: cities.length, tone: 'info', icon: '◎', to: '/rooms', hint: 'Manage locations →' }
  ];
  const roomChart = ['Operational', 'Maintenance', 'Offline'].map(x => [x, rooms.filter(r => r.status === x).length]);
  const roomRows = rooms.map(r => ({
    ...r,
    location: locationNames[r.locationId] || r.locationId,
    capacityLabel: `${r.capacity} ${r.capacityUnit || 'kg'}`
  }));
  return { kpis, cities, byStatus, roomChart, recentAlerts, alertTotal, roomRows };
}

function CityCard({ city }) {
  const { latestObservation: obs, lastFetchedAt, isStale } = city.weather;
  const minutes = lastFetchedAt ? Math.max(0, Math.round((Date.now() - new Date(lastFetchedAt)) / 60000)) : null;
  const stale = isStale || minutes === null || minutes > 120;

  return (
    <div className="city-card">
      <div className="city-head">
        <div>
          <h3>{city.name}</h3>
          <small className="text-[#0d2229]/55">{city.region}</small>
        </div>
        <Badge value={stale ? 'Stale' : 'Live'} />
      </div>

      <div className="city-stats">
        <div className="city-temp">{obs ? `${obs.temperatureC}°C` : 'No data'}</div>
        {obs && <span className="city-humidity">Humidity {obs.humidity}%</span>}
      </div>

      <div className="city-meta">
        <div>Last fetched: {lastFetchedAt ? `${show(lastFetchedAt)} (${minutes} min ago)` : 'never'}</div>
        {city.error && <div className="Warning">{city.error}</div>}
      </div>
    </div>
  );
}

export function Dashboard() {
  const isAdmin = useAuth().user.role === 'Admin';
  const navigate = useNavigate();
  const [alertPage, setAlertPage] = useState(1);
  const [roomPage, setRoomPage] = useState(1);
  const s = useLoad(signal => loadDashboard(signal, alertPage), [alertPage]);
  const [message, setMessage] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');

  const poll = async () => {
    setBusy(true);
    setMessage('');
    setError('');
    try {
      await api.post('/weather/poll-now');
      await s.reload();
      setMessage('Weather poll finished and city data refreshed.');
    } catch (e) {
      setError(e.message);
    }
    setBusy(false);
  };

  return (
    <>
      <Hero
        kicker="Facility overview"
        title="Weather risk overview"
        text="Live outdoor weather risk across monitored cities, operational rooms and open alerts."
        actions={(
          <>
            <button type="button" className="btn-secondary !bg-white/10 !text-[#ece3d1] !border-white/20 hover:!bg-white/20" onClick={s.reload}>
              ↻ Refresh
            </button>
            {isAdmin && (
              <button type="button" onClick={poll} disabled={busy}>
                {busy ? 'Polling…' : 'Trigger Weather Poll Now'}
              </button>
            )}
          </>
        )}
      />

      <Banner text={message} tone="success" onClose={() => setMessage('')} />
      <Banner text={error} onClose={() => setError('')} />

      <State s={s}>
        {d => (
          <>
            <section>
              <div className="flex items-center justify-between mb-3">
                <h2>Summary</h2>
                <span className="text-xs text-[#ece3d1]/60">Click a card to open details</span>
              </div>
              <div className="kpi-grid">
                {d.kpis.map(k => (
                  <button key={k.label} type="button" className={`kpi-card ${k.tone}`} onClick={() => navigate(k.to)}>
                    <div className="kpi-top">
                      <span className="kpi-label">{k.label}</span>
                      <span className={`kpi-icon ${k.tone}`} aria-hidden="true">{k.icon}</span>
                    </div>
                    <div className="kpi-bottom">
                      <div className="kpi-value">{k.value}</div>
                      <span className="kpi-hint">{k.hint}</span>
                    </div>
                  </button>
                ))}
              </div>
            </section>

            <div className="chart-grid">
              <BarChart
                title="Outdoor temperature by city"
                unit="°C"
                rows={d.cities.filter(c => c.weather.latestObservation).map(c => [c.name, c.weather.latestObservation.temperatureC])}
              />
              <BarChart title="Alerts by status" rows={d.byStatus} />
              <BarChart title="Rooms by status" rows={d.roomChart} />
            </div>

            <div className="dash-split">
              <section className="panel">
                <div className="panel-head">
                  <div className="panel-title-wrap">
                    <h2>Recent alerts</h2>
                    <span className="count-pill">{d.alertTotal}</span>
                  </div>
                  <button type="button" className="btn-secondary btn-sm" onClick={() => navigate('/alerts')}>
                    View all alerts →
                  </button>
                </div>
                <Table
                  rows={d.recentAlerts}
                  cols={['severity', 'state', 'message', 'raisedAt']}
                  onRow={() => navigate('/alerts')}
                  emptyText="No alerts recorded yet."
                  render={{
                    severity: v => <Badge value={v} />,
                    state: v => <Badge value={v} />
                  }}
                />
                <Pager page={alertPage} total={d.alertTotal} onChange={setAlertPage} />
              </section>

              <section className="panel">
                <div className="panel-head">
                  <div className="panel-title-wrap">
                    <h2>Outdoor weather</h2>
                    <span className="count-pill">{d.cities.length} cities</span>
                  </div>
                  <span className="text-xs text-[#0d2229]/60">Stale &gt; 2h</span>
                </div>
                {d.cities.length ? (
                  <div className="dash-city-list">{d.cities.map(c => <CityCard key={c.id} city={c} />)}</div>
                ) : (
                  <div className="empty-state">No locations yet.</div>
                )}
              </section>
            </div>

            <section className="panel">
              <div className="panel-head">
                <div className="panel-title-wrap">
                  <h2>Cold rooms overview</h2>
                  <span className="count-pill">{d.roomRows.length}</span>
                </div>
                <button type="button" className="btn-secondary btn-sm" onClick={() => navigate('/rooms')}>
                  Manage rooms →
                </button>
              </div>
              <Table
                rows={d.roomRows.slice((roomPage - 1) * PAGE_SIZE, roomPage * PAGE_SIZE)}
                cols={['name', 'location', 'capacityLabel', 'status']}
                onRow={() => navigate('/rooms')}
                emptyText="No rooms configured yet."
                render={{ status: v => <Badge value={v} /> }}
              />
              <Pager page={roomPage} total={d.roomRows.length} onChange={setRoomPage} />
            </section>
          </>
        )}
      </State>
    </>
  );
}
