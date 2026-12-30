import { useCallback, useEffect, useRef, useState } from 'react';

export function useLoad(fn, deps = []) {
  const [s, set] = useState({ loading: true });
  const abortRef = useRef();
  const load = useCallback(() => {
    abortRef.current?.abort();
    const controller = new AbortController();
    abortRef.current = controller;
    set({ loading: true });
    return fn(controller.signal).then(
      data => {
        if (!controller.signal.aborted) set({ data });
      },
      e => {
        if (!controller.signal.aborted && e?.name !== 'CanceledError' && e?.code !== 'ERR_CANCELED') {
          set({ error: e.message });
        }
      }
    );
  }, deps);
  useEffect(() => {
    load();
    return () => abortRef.current?.abort();
  }, [load]);
  return { ...s, reload: load, setData: f => set(p => ({ data: f(p.data) })) };
}

export function Banner({ text, onClose }) {
  return text ? <p role="alert" className="banner">{text} <button type="button" onClick={onClose}>Dismiss</button></p> : null;
}

export function State({ s, children }) {
  const [hidden, setHidden] = useState();
  if (s.loading) return <div className="spinner" role="status" aria-label="Loading" />;
  if (s.error) return <><Banner text={hidden === s ? '' : s.error} onClose={() => setHidden(s)} /><button onClick={s.reload}>Try again</button></>;
  return children(s.data);
}

const label = k => k.replace(/([A-Z])/g, ' $1').replace(/^./, x => x.toUpperCase()).replace(/ C$/, ' (°C)');
export const show = v => /^\d{4}-\d\d-\d\dT/.test(v) ? new Date(v).toLocaleString() : String(v ?? '');

export const Table = ({ rows, cols, actions, onRow }) => !rows.length ? <p>Nothing here yet.</p> :
  <div className="scroll"><table><thead><tr>{cols.map(c => <th key={c}>{label(c)}</th>)}{actions && <th />}</tr></thead>
  <tbody>{rows.map((r, i) => <tr key={r.id ?? i} onClick={() => onRow?.(r)}>{cols.map(c => <td key={c}>{show(r[c])}</td>)}{actions && <td onClick={e => e.stopPropagation()}>{actions(r)}</td>}</tr>)}</tbody></table></div>;

// field: [name, type or array of options]; an option is a value or [value, label]
export function Form({ title, fields, initial = {}, submitLabel = 'Save', onSave, onClose }) {
  const [error, setError] = useState(''), [busy, setBusy] = useState(false);
  async function submit(e) {
    e.preventDefault(); setBusy(true);
    const v = Object.fromEntries(new FormData(e.target));
    fields.forEach(([n, t]) => {
      if (t === 'number' || (n.endsWith('Id') && v[n] !== '' && !Number.isNaN(+v[n]))) v[n] = +v[n];
      if (n === 'isActive') v[n] = v[n] === 'true';
    });
    try { await onSave(v); onClose?.(); } catch (x) { setError(x.message); setBusy(false); }
  }
  return <div className="modal"><form className={fields.length > 4 ? 'wide' : ''} onSubmit={submit}><h2>{title}</h2>
    {fields.map(([n, t = 'text']) => <label key={n}>{label(n)}
      {Array.isArray(t) ? <select name={n} defaultValue={initial[n]} required>{t.map(o => { const [v, l] = [].concat(o); return <option key={v} value={v}>{l ?? v}</option>; })}</select>
      : <input name={n} type={t} step="any" min={n === 'capacity' || n === 'quantity' ? 0.01 : undefined} defaultValue={initial[n]} required={n !== 'note' && n !== 'overrideReason'} />}</label>)}
    <Banner text={error} onClose={() => setError('')} />
    <div className="actions"><button disabled={busy}>{submitLabel}</button> {onClose && <button type="button" onClick={onClose}>Cancel</button>}</div></form></div>;
}
