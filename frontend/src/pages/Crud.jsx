import { useState } from 'react';
import { api, list } from '../api/client';
import { useAuth } from '../context/AuthContext';
import { useLoad, State, Table, Form, Banner } from '../ui';

export const get = (url, params, signal) => api.get(url, { params, signal }).then(r => r.data);
export const Hero = ({ title, text, icon }) => <header className="hero"><div><h1>{title}</h1><p>{text}</p></div><span aria-hidden="true">{icon}</span></header>;

// One table with Add, Edit and Delete (Admin only)
export function Crud({ title, path, cols, fields, names = {}, extra, onChange, canEdit = true, canDelete = true }) {
  const isAdmin = useAuth().user.role === 'Admin';
  const s = useLoad(() => get(path), [path]);
  const [edit, setEdit] = useState(null), [error, setError] = useState('');
  const changed = () => { s.reload(); onChange?.(); };
  const remove = async row => {
    if (!window.confirm(`Delete ${row.name}? It will be hidden, and its history is kept.`)) return;
    try { await api.delete(`${path}/${row.id}`); setError(''); changed(); } catch (e) { setError(e.message); }
  };
  const readable = rows => rows.map(r => ({ ...r, ...Object.fromEntries(Object.entries(names).map(([k, map]) => [k, map[r[k]] ?? r[k]])) }));
  return <section><h2>{title}</h2>
    {isAdmin && <button onClick={() => setEdit({})}>Add</button>}
    <Banner text={error} onClose={() => setError('')} />
    <State s={s}>{d => <Table rows={readable(list(d))} cols={cols} actions={shown => {
      const row = list(d).find(x => x.id === shown.id);
      return <>{isAdmin && canEdit && <button onClick={() => setEdit(row)}>Edit</button>}{isAdmin && canDelete && <button className="danger" onClick={() => remove(row)}>Delete</button>}{extra?.(row, s.reload)}</>;
    }} />}</State>
    {edit && <Form title={`${edit.id ? 'Edit' : 'Add'}: ${title}`} fields={fields} initial={edit} onClose={() => setEdit(null)}
      onSave={async v => { await (edit.id ? api.put(`${path}/${edit.id}`, v) : api.post(path, v)); changed(); }} />}
  </section>;
}
