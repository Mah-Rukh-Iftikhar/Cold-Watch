import { useEffect, useRef, useState } from 'react';
import { api, list } from '../api/client';
import { useAuth } from '../context/AuthContext';
import { useLoad, State, Table, Form, Banner, Badge, Dialog, show } from '../ui';
import { Hero, get } from './Crud';

const words = k => k.replace(/([A-Z])/g, ' $1').replace(/ c$/i, ' (°C)').toLowerCase().replace(/^./, x => x.toUpperCase());

function Section({ title, data, empty }) {
  return (
    <section className="box">
      <h3>{title}</h3>
      {data ? (
        <dl>
          {Object.entries(data).map(([k, v]) => (
            <div className="row" key={k}>
              <dt>{words(k)}</dt>
              <dd>{typeof v === 'object' && v ? JSON.stringify(v) : show(v) || '—'}</dd>
            </div>
          ))}
        </dl>
      ) : (
        <p className="text-sm text-[#0d2229]/60">{empty}</p>
      )}
    </section>
  );
}

function Audit({ alert: a, room, onClose }) {
  return (
    <Dialog label="Alert audit" onClose={onClose}>
      <header className="audit-head">
        <div>
          <div className="flex flex-wrap gap-2">
            <Badge value={a.severity} />
            <Badge value={a.state} />
          </div>
          <h2>{a.message}</h2>
        </div>
        <button type="button" className="btn-secondary btn-sm" onClick={onClose}>Close</button>
      </header>
      <div className="audit-grid">
        <Section title="Alert" data={{ room: room || a.roomId, raisedAt: a.raisedAt, lastUpdated: a.updatedAt }} />
        <Section title="Triggering weather reading" data={a.triggeringReading} empty="No reading recorded." />
        <Section title="Rule at the time" data={a.ruleSnapshot} empty="No rule recorded." />
        <Section title="Acknowledgement" data={a.acknowledgement} empty="Not acknowledged yet." />
        {a.resolution && <Section title="Resolution" data={a.resolution} />}
      </div>
    </Dialog>
  );
}

export function Alerts() {
  const { role } = useAuth().user;
  const [q, setQ] = useState({ page: 1, pageSize: 10 });
  const [action, setAction] = useState(null);
  const [detail, setDetail] = useState(null);
  const [error, setError] = useState('');
  const [notice, setNotice] = useState('');
  const since = useRef(null);

  const places = useLoad(signal => Promise.all([get('/locations', undefined, signal), get('/rooms', undefined, signal)]));
  const s = useLoad(async signal => {
    const started = new Date().toISOString();
    const d = await get('/alerts', q, signal);
    if (!signal?.aborted) since.current = started;
    return d;
  }, [q]);

  useEffect(() => {
    since.current = null;
    const controller = new AbortController();
    const timer = setInterval(async () => {
      const updatedSince = since.current;
      if (!updatedSince || controller.signal.aborted) return;
      try {
        const started = new Date().toISOString();
        const changed = await get('/alerts', { updatedSince, pageSize: 100 }, controller.signal);
        if (controller.signal.aborted || since.current !== updatedSince) return;
        if (list(changed).length > 0) {
          await s.reload();
        } else {
          since.current = started;
        }
        setError('');
      } catch (e) {
        if (!controller.signal.aborted && e?.name !== 'CanceledError' && e?.code !== 'ERR_CANCELED') {
          setError('Live updates paused: ' + e.message);
        }
      }
    }, 30000);
    return () => {
      controller.abort();
      clearInterval(timer);
    };
  }, [q, s.reload]);

  const filter = e => {
    const { name, value, type } = e.target;
    let v = value;
    if (type === 'date' && value) {
      v = new Date(`${value}T${name === 'to' ? '23:59:59.999' : '00:00:00'}`).toISOString();
    } else if ((name === 'locationId' || name === 'roomId') && value !== '') {
      v = Number(value);
    }
    setQ({ ...q, page: 1, [name]: v === '' ? undefined : v });
  };

  const pick = (name, label, options) => (
    <select name={name} aria-label={label} onChange={filter}>
      <option value="">All {label}</option>
      {options.map(([v, l]) => <option key={v} value={v}>{l}</option>)}
    </select>
  );
  const same = a => a.map(x => [x, x]);
  const audit = row => get(`/alerts/${row.id}`).then(setDetail, e => setError(e.message));
  const activeFilters = ['locationId', 'roomId', 'severity', 'status', 'from', 'to'].filter(k => q[k] !== undefined).length;

  return (
    <>
      <Hero
        kicker="Live monitoring"
        title="Outdoor weather risk alerts"
        text="Click any alert row to inspect its triggering weather reading, rule snapshot and acknowledgement audit."
        actions={(
          <>
            <span className="live-badge"><span className="live-dot" /> Live · 30s</span>
            <button type="button" className="btn-secondary !bg-white/10 !text-[#ece3d1] !border-white/20 hover:!bg-white/20" onClick={s.reload}>
              ↻ Refresh
            </button>
          </>
        )}
      />

      <div className="filters-card">
        <form className="filters" onReset={() => setQ({ page: 1, pageSize: 10 })} onSubmit={e => e.preventDefault()}>
          <State s={places}>
            {([l, r]) => (
              <>
                <label>Location{pick('locationId', 'locations', list(l).map(x => [x.id, x.name]))}</label>
                <label>Room{pick('roomId', 'rooms', list(r).map(x => [x.id, x.name]))}</label>
              </>
            )}
          </State>
          <label>Severity{pick('severity', 'severities', same(['Warning', 'Critical']))}</label>
          <label>Status{pick('status', 'statuses', same(['Open', 'Acknowledged', 'Resolved']))}</label>
          <label>From<input type="date" name="from" onChange={filter} /></label>
          <label>To<input type="date" name="to" onChange={filter} /></label>
          <div className="filter-actions">
            <button type="reset" className="btn-secondary btn-sm">
              Clear filters{activeFilters ? ` (${activeFilters})` : ''}
            </button>
          </div>
        </form>
      </div>

      <Banner text={notice} tone="success" onClose={() => setNotice('')} />
      <Banner text={error} onClose={() => setError('')} />

      <section className="panel">
        <State s={s}>
          {d => {
            const rows = list(d);
            const start = rows.length ? (q.page - 1) * q.pageSize + 1 : 0;
            const end = start ? start + rows.length - 1 : 0;
            return (
              <>
                <Table
                  rows={rows}
                  cols={['severity', 'state', 'message', 'raisedAt']}
                  onRow={audit}
                  emptyText="No alerts match the current filters."
                  render={{
                    severity: v => <Badge value={v} />,
                    state: v => <Badge value={v} />
                  }}
                  actions={a => (
                    <>
                      {a.state === 'Open' && (
                        <button type="button" className="btn-sm" onClick={() => setAction({ alert: a, type: 'acknowledge' })}>
                          Acknowledge
                        </button>
                      )}
                      {a.state !== 'Resolved' && (
                        <button type="button" className="btn-dark btn-sm" onClick={() => setAction({ alert: a, type: 'resolve' })}>
                          Resolve
                        </button>
                      )}
                      <button type="button" className="btn-secondary btn-sm" onClick={() => audit(a)}>
                        Audit
                      </button>
                    </>
                  )}
                />
                <div className="pagination-bar">
                  <span>Showing {start}–{end} of {d.totalCount}</span>
                  <div className="pagination-btns">
                    <button type="button" className="btn-secondary btn-sm" disabled={q.page === 1} onClick={() => setQ({ ...q, page: q.page - 1 })}>
                      ← Previous
                    </button>
                    <span>Page {q.page}</span>
                    <button type="button" className="btn-secondary btn-sm" disabled={q.page * q.pageSize >= d.totalCount} onClick={() => setQ({ ...q, page: q.page + 1 })}>
                      Next →
                    </button>
                  </div>
                </div>
              </>
            );
          }}
        </State>
      </section>

      {action && (
        <Form
          title={action.type === 'acknowledge' ? 'Acknowledge alert' : 'Resolve alert'}
          submitLabel="Confirm"
          onClose={() => setAction(null)}
          fields={action.type === 'acknowledge' ? [['note']] : role === 'Operator' ? [] : [['overrideReason']]}
          onSave={async v => {
            await api.post(`/alerts/${action.alert.id}/${action.type}`, v);
            setNotice(action.type === 'acknowledge' ? 'Alert acknowledged.' : 'Alert resolved.');
            s.reload();
          }}
        />
      )}

      {detail && (
        <Audit
          alert={detail}
          room={list(places.data?.[1]).find(r => r.id === detail.roomId)?.name}
          onClose={() => setDetail(null)}
        />
      )}
    </>
  );
}
