import { useState } from 'react';
import { api, list } from '../api/client';
import { useAuth } from '../context/AuthContext';
import { useLoad, State, Table, Form } from '../ui';

export const get = (u, params) => api.get(u, { params }).then(r => r.data);
export const opts = a => a.map(x => [x.id, x.name]);
export const useRole = () => useAuth().user.role;

export const band = [
  ['minTempC', 'number'],
  ['maxTempC', 'number'],
  ['minHumidity', 'number'],
  ['maxHumidity', 'number'],
];

export function Crud({ title, path, cols, fields, extra }) {
  const canEdit = useRole() === 'Admin';
  const s = useLoad(() => get(path), [path]);
  const [edit, setEdit] = useState(null);

  return (
    <section>
      <h2>{title}</h2>
      {canEdit && <button onClick={() => setEdit({})}>Add</button>}
      <State s={s}>
        {d => (
          <Table
            rows={list(d)}
            cols={cols}
            actions={r => (
              <>
                {canEdit && path !== '/users' && <button onClick={() => setEdit(r)}>Edit</button>}
                {extra?.(r)}
              </>
            )}
          />
        )}
      </State>
      {edit && (
        <Form
          title={title}
          fields={fields}
          initial={edit}
          onClose={() => setEdit(null)}
          onSave={async v => {
            await (edit.id ? api.put(`${path}/${edit.id}`, v) : api.post(path, v));
            s.reload();
          }}
        />
      )}
    </section>
  );
}
