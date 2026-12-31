import { useRef, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { api, list } from '../api/client';
import { useAuth } from '../context/AuthContext';
import { useLoad, State, Banner, Badge, Table } from '../ui';
import { Hero, get } from './Crud';

const PAGE_SIZE = 5;
const openCount = (severity, signal) => get('/alerts', { severity, status: 'Open', pageSize: 1 }, signal).then(d => d.totalCount);
const countBy = (status, signal) => get('/alerts', { status, pageSize: 1 }, signal).then(d => d.totalCount);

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

function WeatherPillChart({ cities }) {
  const scrollRef = useRef(null);
  const withObs = cities.filter(c => c.weather.latestObservation);
  const maxVal = Math.max(1, ...withObs.flatMap(c => [Math.abs(c.weather.latestObservation.temperatureC), c.weather.latestObservation.humidity]));
  const avgTemp = withObs.length
    ? (withObs.reduce((sum, c) => sum + c.weather.latestObservation.temperatureC, 0) / withObs.length).toFixed(1)
    : '—';

  const scrollByDir = dir => {
    const el = scrollRef.current;
    if (!el) return;
    el.scrollBy({ left: dir * Math.max(200, Math.round(el.clientWidth * 0.6)), behavior: 'smooth' });
  };

  const handleWheel = e => {
    const el = scrollRef.current;
    if (!el || el.scrollWidth <= el.clientWidth) return;
    if (Math.abs(e.deltaY) > Math.abs(e.deltaX)) {
      el.scrollLeft += e.deltaY;
      e.preventDefault();
    }
  };

  return (
    <section className="dash-card">
      <div className="vchart-head">
        <div>
          <small>Outdoor weather overview</small>
          <div className="chart-big-num">{avgTemp}{withObs.length ? '°C avg' : ''}</div>
        </div>
        <span className="pill">{cities.length} monitored {cities.length === 1 ? 'city' : 'cities'}</span>
      </div>

      <div className="vchart-wrap">
        {withObs.length > 5 && (
          <button
            type="button"
            className="vchart-nav"
            aria-label="Scroll cities left"
            onClick={() => scrollByDir(-1)}
          >
            ‹
          </button>
        )}
        <div ref={scrollRef} className="vchart-body" onWheel={handleWheel}>
          {withObs.length ? withObs.map(c => {
            const { temperatureC, humidity } = c.weather.latestObservation;
            const tPct = Math.max(10, Math.round((Math.abs(temperatureC) / maxVal) * 100));
            const hPct = Math.max(10, Math.round((humidity / maxVal) * 100));
            const minutes = c.weather.lastFetchedAt ? Math.max(0, Math.round((Date.now() - new Date(c.weather.lastFetchedAt)) / 60000)) : null;
            const stale = c.weather.isStale || minutes === null || minutes > 120;
            return (
              <div key={c.id} className="vbar-col" title={`${c.name}: ${temperatureC}°C, ${humidity}% humidity (${stale ? 'Stale' : 'Live'})`}>
                <div className="vbar-track">
                  <div className="vbar-pill temp" style={{ height: `${tPct}%` }} />
                  <div className="vbar-pill humidity" style={{ height: `${hPct}%` }} />
                </div>
                <span className="vbar-label">{c.name}</span>
                <span className="text-[11px] text-[#94a3b8]">{temperatureC}°C · {humidity}%</span>
              </div>
            );
          }) : <div className="empty-state w-full">No weather observations yet.</div>}
        </div>
        {withObs.length > 5 && (
          <button
            type="button"
            className="vchart-nav"
            aria-label="Scroll cities right"
            onClick={() => scrollByDir(1)}
          >
            ›
          </button>
        )}
      </div>

      <div className="vchart-legend">
        <span><span className="legend-dot bg-[#2e5964]" />Temperature (°C)</span>
        <span><span className="legend-dot bg-[#d97706]" />Humidity (%)</span>
      </div>
    </section>
  );
}

function DonutChart({ title, centerLabel, segments }) {
  const total = segments.reduce((sum, s) => sum + s.value, 0);
  const radius = 48;
  const circumference = 2 * Math.PI * radius;
  let offset = 0;

  return (
    <div className="donut-block">
      <div className="donut-title">{title}</div>
      <div className="donut-row">
        <div className="donut-svg-wrap">
          <svg viewBox="0 0 120 120" className="h-full w-full -rotate-90">
            <circle cx="60" cy="60" r={radius} fill="none" stroke="#f1f5f9" strokeWidth="14" />
            {total > 0 && segments.map(seg => {
              const frac = seg.value / total;
              const dash = frac * circumference;
              const el = (
                <circle
                  key={seg.label}
                  cx="60"
                  cy="60"
                  r={radius}
                  fill="none"
                  stroke={seg.color}
                  strokeWidth="14"
                  strokeDasharray={`${dash} ${circumference}`}
                  strokeDashoffset={-offset}
                  strokeLinecap={seg.value === total ? 'butt' : 'round'}
                />
              );
              offset += dash;
              return el;
            })}
          </svg>
          <div className="donut-center">
            <small>{centerLabel}</small>
            <strong>{total}</strong>
          </div>
        </div>

        <div className="donut-legend">
          {segments.map(seg => (
            <div key={seg.label} className="donut-legend-item">
              <span className="donut-legend-label">
                <span className="h-2.5 w-2.5 rounded-full shrink-0" style={{ backgroundColor: seg.color }} />
                <span>{seg.label}</span>
              </span>
              <strong className="text-[#111827]">{seg.value}</strong>
            </div>
          ))}
        </div>
      </div>
    </div>
  );
}

function RecentAlertsCard({ refreshKey, onOpenAlerts }) {
  const [alertPage, setAlertPage] = useState(1);
  const alerts = useLoad(
    signal => get('/alerts', { page: alertPage, pageSize: PAGE_SIZE }, signal),
    [alertPage, refreshKey]
  );
  const total = alerts.data?.totalCount ?? list(alerts.data).length;

  return (
    <section className="panel">
      <div className="panel-head">
        <div className="panel-title-wrap">
          <h2>Recent alerts</h2>
          {alerts.data && <span className="count-pill">{total}</span>}
        </div>
        <button type="button" className="btn-secondary btn-sm" onClick={onOpenAlerts}>
          View all →
        </button>
      </div>
      <State s={alerts}>
        {d => {
          const rows = list(d);
          const count = d?.totalCount ?? rows.length;
          return (
            <>
              <Table
                rows={rows}
                cols={['severity', 'state', 'message', 'raisedAt']}
                onRow={onOpenAlerts}
                emptyText="No alerts recorded yet."
                render={{
                  severity: v => <Badge value={v} />,
                  state: v => <Badge value={v} />
                }}
              />
              <Pager page={alertPage} total={count} onChange={setAlertPage} />
            </>
          );
        }}
      </State>
    </section>
  );
}

async function loadDashboard(signal) {
  const [critical, warning, openCountVal, ackCountVal, resolvedCountVal, roomsRes, locationsRes] = await Promise.all([
    openCount('Critical', signal),
    openCount('Warning', signal),
    countBy('Open', signal),
    countBy('Acknowledged', signal),
    countBy('Resolved', signal),
    get('/rooms', undefined, signal),
    get('/locations', undefined, signal)
  ]);

  const rooms = list(roomsRes);
  const locations = list(locationsRes);
  const locationNames = Object.fromEntries(locations.map(l => [l.id, l.name]));

  const cities = await Promise.all(locations.map(async l => {
    try { return { ...l, weather: await get(`/locations/${l.id}/weather`, undefined, signal) }; }
    catch (e) { if (signal?.aborted) throw e; return { ...l, weather: {}, error: e.message }; }
  }));

  const operationalCount = rooms.filter(r => r.status === 'Operational').length;
  const maintenanceCount = rooms.filter(r => r.status === 'Maintenance').length;
  const offlineCount = rooms.filter(r => r.status === 'Offline').length;

  const kpis = [
    { label: 'Open critical alerts', value: critical, tone: 'critical', icon: '!', to: '/alerts' },
    { label: 'Open warning alerts', value: warning, tone: 'warning', icon: '▲', to: '/alerts' },
    { label: 'Operational rooms', value: operationalCount, tone: 'safe', icon: '✓', to: '/rooms' },
    { label: 'Monitored cities', value: cities.length, tone: 'info', icon: '◎', to: '/rooms' }
  ];

  const alertSegments = [
    { label: 'Open', value: openCountVal, color: '#9b2c32' },
    { label: 'Acknowledged', value: ackCountVal, color: '#c27b00' },
    { label: 'Resolved', value: resolvedCountVal, color: '#2b7a6b' }
  ];
  const roomSegments = [
    { label: 'Operational', value: operationalCount, color: '#2e5964' },
    { label: 'Maintenance', value: maintenanceCount, color: '#c27b00' },
    { label: 'Offline', value: offlineCount, color: '#9b2c32' }
  ];

  const roomRows = rooms.map(r => ({
    ...r,
    location: locationNames[r.locationId] || r.locationId,
    capacityLabel: `${r.capacity} ${r.capacityUnit || 'kg'}`
  }));

  return { kpis, cities, alertSegments, roomSegments, roomRows };
}

export function Dashboard() {
  const isAdmin = useAuth().user.role === 'Admin';
  const navigate = useNavigate();
  const [roomPage, setRoomPage] = useState(1);
  const [refreshKey, setRefreshKey] = useState(0);
  const s = useLoad(signal => loadDashboard(signal), []);
  const [message, setMessage] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');

  const refresh = () => {
    setRefreshKey(k => k + 1);
    return s.reload();
  };

  const poll = async () => {
    setBusy(true);
    setMessage('');
    setError('');
    try {
      await api.post('/weather/poll-now');
      await refresh();
      setMessage('Weather poll finished and city data refreshed.');
    } catch (e) {
      setError(e.message);
    }
    setBusy(false);
  };

  return (
    <>
      <Hero
        title="Dashboard Overview"
        text="Monitor live outdoor weather risk, room readiness and recent alerts."
        actions={(
          <>
            <button type="button" className="btn-secondary" onClick={refresh}>↻ Refresh</button>
            {isAdmin && (
              <button type="button" onClick={poll} disabled={busy}>
                {busy ? 'Polling…' : 'Trigger Weather Poll'}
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
            {/* Top row: Outdoor chart left, 2x2 KPI quadrant card right */}
            <div className="dash-row">
              <WeatherPillChart cities={d.cities} />

              <section className="kpi-quad" aria-label="Key metrics">
                {d.kpis.map(k => (
                  <button key={k.label} type="button" className="kpi-cell" onClick={() => navigate(k.to)}>
                    <span className={`kpi-circle ${k.tone}`} aria-hidden="true">{k.icon}</span>
                    <div>
                      <div className="kpi-label">{k.label}</div>
                      <div className="kpi-value mt-1">{k.value}</div>
                    </div>
                  </button>
                ))}
              </section>
            </div>

            {/* Bottom row: Recent alerts + rooms left, Donut breakdown card right */}
            <div className="dash-row">
              <div className="space-y-5 min-w-0">
                <RecentAlertsCard refreshKey={refreshKey} onOpenAlerts={() => navigate('/alerts')} />

                <section className="panel">
                  <div className="panel-head">
                    <div className="panel-title-wrap">
                      <h2>Cold rooms overview</h2>
                      <span className="count-pill">{d.roomRows.length}</span>
                    </div>
                    <button type="button" className="btn-secondary btn-sm" onClick={() => navigate('/rooms')}>
                      Manage →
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
              </div>

              <section className="dash-card">
                <div className="panel-head mb-1">
                  <h2>Status breakdown</h2>
                  <span className="text-xs text-[#94a3b8]">Live snapshot</span>
                </div>
                <DonutChart title="Alerts by status" centerLabel="Total" segments={d.alertSegments} />
                <DonutChart title="Rooms by status" centerLabel="Rooms" segments={d.roomSegments} />
              </section>
            </div>
          </>
        )}
      </State>
    </>
  );
}
