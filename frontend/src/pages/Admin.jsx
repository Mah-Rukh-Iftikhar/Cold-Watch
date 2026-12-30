import { useState } from 'react';
import { api } from '../api/client';
import { Banner } from '../ui';
import { Crud, Hero } from './Crud';

export function Admin() {
  const [error, setError] = useState('');
  const toggle = async (rule, reload) => {
    try { await api.put(`/alert-rules/${rule.id}`, { ...rule, isActive: !rule.isActive }); setError(''); reload(); }
    catch (e) { setError(e.message); }
  };
  return <>
    <Hero title="Rules and users" text="Alert thresholds and who can sign in." icon="⚙️" />
    <Banner text={error} onClose={() => setError('')} />
    <Crud title="Alert rules" path="/alert-rules" canDelete={false} cols={['name', 'threshold', 'severity', 'isActive']}
      fields={[['name'], ['threshold', 'number'], ['severity', ['Warning', 'Critical']], ['isActive', [['true', 'Active'], ['false', 'Off']]]]}
      extra={(r, reload) => <button onClick={() => toggle(r, reload)}>{r.isActive ? 'Turn off' : 'Turn on'}</button>} />
    <Crud title="Users" path="/users" canDelete={false} canEdit={false} cols={['username', 'role']}
      fields={[['username'], ['password', 'password'], ['role', ['Operator', 'RegionalManager', 'Admin']]]} />
  </>;
}
