import { useState } from 'react';
import { api, list } from '../api/client';
import { useAuth } from '../context/AuthContext';
import { useLoad, State, Table, Form, Banner } from '../ui';

export const get = (url, params, signal) => api.get(url, { params, signal }).then(r => r.data);

export const Hero = ({ title, text, kicker, actions }) => (
  <header className="hero">
    <div>
      {kicker && <small className="text-[#a9d3d1] mb-1">{kicker}</small>}
      <h1>{title}</h1>
      <p>{text}</p>
    </div>
    {actions && <div className="hero-actions">{actions}</div>}
  </header>
);

// One table card with Add, Edit and Delete (Admin only)
export function Crud({ title, path, idKey = 'id', listParams, normalize, cols, fields, names = {}, extra, onChange, canEdit = true, canDelete = true, render = {} }) {
  const isAdmin = useAuth().user.role === 'Admin';
  const s = useLoad(signal => get(path, listParams, signal), [path]);
  const [edit, setEdit] = useState(null);
  const [error, setError] = useState('');
  const [notice, setNotice] = useState('');

  const changed = msg => {
    setError('');
    setNotice(msg);
    s.reload();
    onChange?.();
  };

  const remove = async row => {
    if (!window.confirm(`Delete ${row.name}? It will be hidden and its history is kept.`)) return;
    try {
      await api.delete(`${path}/${row[idKey]}`);
      changed(`${row.name} removed.`);
    } catch (e) {
      setError(e.message);
    }
  };

  const readable = rows => rows.map(r => ({
    ...r,
    ...Object.fromEntries(Object.entries(names).map(([k, map]) => [k, map[r[k]] ?? r[k]]))
  }));

  const count = s.data ? list(s.data).length : null;

  return (
    <section className="panel">
      <div className="panel-head">
        <div className="panel-title-wrap">
          <h2>{title}</h2>
          {count !== null && <span className="count-pill">{count}</span>}
        </div>
        {isAdmin && (
          <button type="button" className="btn-dark btn-sm" onClick={() => setEdit({})}>
            + Add {title.replace(/s$/, '').toLowerCase()}
          </button>
        )}
      </div>

      <Banner text={notice} tone="success" onClose={() => setNotice('')} />
      <Banner text={error} onClose={() => setError('')} />

      <State s={s}>
        {d => (
          <Table
            rows={readable(list(d))}
            cols={cols}
            render={render}
            emptyText={`No ${title.toLowerCase()} added yet.`}
            actions={shown => {
              const row = list(d).find(x => x[idKey] === shown[idKey]);
              return (
                <>
                  {isAdmin && canEdit && <button type="button" className="btn-secondary btn-sm" onClick={() => setEdit(row)}>Edit</button>}
                  {isAdmin && canDelete && <button type="button" className="btn-danger btn-sm" onClick={() => remove(row)}>Delete</button>}
                  {extra?.(row, s.reload)}
                </>
              );
            }}
          />
        )}
      </State>

      {edit && (
        <Form
          title={`${edit[idKey] ? 'Edit' : 'Add'} ${title.replace(/s$/, '').toLowerCase()}`}
          fields={fields}
          initial={edit}
          onClose={() => setEdit(null)}
          onSave={async v => {
            const payload = normalize ? normalize(v, edit) : v;
            await (edit[idKey] ? api.put(`${path}/${edit[idKey]}`, payload) : api.post(path, payload));
            changed(`${title.replace(/s$/, '')} saved.`);
          }}
        />
      )}
    </section>
  );
}
