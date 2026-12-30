import { useEffect, useRef, useState } from 'react';
import { api, list } from '../api/client';
import { useAuth } from '../context/AuthContext';
import { useLoad, State, Table, Form, Banner, show } from '../ui';
import { Hero, get } from './Crud';

const words = k => k.replace(/([A-Z])/g, ' $1').replace(/ c$/i, ' (°C)').toLowerCase().replace(/^./, x => x.toUpperCase());

function Section({ title, data, empty }) {
  return <section className="box"><h3>{title}</h3>
    {data ? <dl>{Object.entries(data).map(([k, v]) => <div className="row" key={k}><dt>{words(k)}</dt>
      <dd>{typeof v === 'object' && v ? JSON.stringify(v) : show(v) || '—'}</dd></div>)}</dl> : <p>{empty}</p>}</section>;
}

function Audit({ alert: a, room, onClose }) {
  return <div className="dialog" role="dialog" aria-label="Alert audit"><div>
    <header className="audit-head"><div><span className={`tag ${a.severity}`}>{a.severity}</span><span className="tag">{a.state}</span>
      <h2>{a.message}</h2></div><button onClick={onClose}>Close</button></header>
    <div className="audit-grid">
      <Section title="Alert" data={{ room: room || a.roomId, raisedAt: a.raisedAt, lastUpdated: a.updatedAt }} />
      <Section title="Triggering weather reading" data={a.triggeringReading} empty="No reading recorded." />
      <Section title="Rule at the time" data={a.ruleSnapshot} empty="No rule recorded." />
      <Section title="Acknowledgement" data={a.acknowledgement} empty="Not acknowledged yet." />
      {a.resolution && <Section title="Resolution" data={a.resolution} />}
    </div></div></div>;
}

export function Alerts() {
  const { role } = useAuth().user;
  const [q, setQ] = useState({ page: 1, pageSize: 10 });
  const [action, setAction] = useState(null), [detail, setDetail] = useState(null), [error, setError] = useState('');
  const since = useRef(null);
  const places = useLoad(signal => Promise.all([get('/locations', undefined, signal), get('/rooms', undefined, signal)]));
  const s = useLoad(async signal => {
    const started = new Date().toISOString();
    const d = await get('/alerts', q, signal);
    if (!signal?.aborted) since.current = started;
    return d;
  }, [q]);

  // every 30 seconds, check for changes and reload the page to keep filters and totalCount accurate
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
  const pick = (name, label, options) => <select name={name} aria-label={label} onChange={filter}>
    <option value="">All {label}</option>{options.map(([v, l]) => <option key={v} value={v}>{l}</option>)}</select>;
  const same = a => a.map(x => [x, x]);
  const audit = row => get(`/alerts/${row.id}`).then(setDetail, e => setError(e.message));

  return <>
    <Hero title="Outdoor weather risk alerts" text="Updates every 30 seconds. Click an alert to see its audit history." icon="⛈️" />
    <form className="filters" onReset={() => setQ({ page: 1, pageSize: 10 })} onSubmit={e => e.preventDefault()}>
      <State s={places}>{([l, r]) => <>
        <label>Location{pick('locationId', 'locations', list(l).map(x => [x.id, x.name]))}</label>
        <label>Room{pick('roomId', 'rooms', list(r).map(x => [x.id, x.name]))}</label></>}</State>
      <label>Severity{pick('severity', 'severities', same(['Warning', 'Critical']))}</label>
      <label>Status{pick('status', 'statuses', same(['Open', 'Acknowledged', 'Resolved']))}</label>
      <label>From<input type="date" name="from" onChange={filter} /></label>
      <label>To<input type="date" name="to" onChange={filter} /></label>
      <button type="reset">Clear filters</button>
    </form>
    <Banner text={error} onClose={() => setError('')} />
    <State s={s}>{d => <>
      <Table rows={list(d)} cols={['severity', 'state', 'message', 'raisedAt']} onRow={audit} actions={a => <>
        {a.state === 'Open' && <button onClick={() => setAction({ alert: a, type: 'acknowledge' })}>Acknowledge</button>}
        {a.state !== 'Resolved' && <button onClick={() => setAction({ alert: a, type: 'resolve' })}>Resolve</button>}
        <button onClick={() => audit(a)}>Audit</button></>} />
      <button disabled={q.page === 1} onClick={() => setQ({ ...q, page: q.page - 1 })}>Previous</button> Page {q.page}
      <button disabled={q.page * q.pageSize >= d.totalCount} onClick={() => setQ({ ...q, page: q.page + 1 })}>Next</button>
    </>}</State>
    {action && <Form title={action.type === 'acknowledge' ? 'Acknowledge alert' : 'Resolve alert'} submitLabel="Confirm" onClose={() => setAction(null)}
      fields={action.type === 'acknowledge' ? [['note']] : role === 'Operator' ? [] : [['overrideReason']]}
      onSave={async v => { await api.post(`/alerts/${action.alert.id}/${action.type}`, v); s.reload(); }} />}
    {detail && <Audit alert={detail} room={list(places.data?.[1]).find(r => r.id === detail.roomId)?.name} onClose={() => setDetail(null)} />}
  </>;
}
