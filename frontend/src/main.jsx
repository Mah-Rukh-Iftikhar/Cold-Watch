import { createRoot } from 'react-dom/client';
import { BrowserRouter, Routes, Route, NavLink, Navigate, Outlet, useLocation } from 'react-router-dom';
import { AuthProvider, ProtectedRoute, useAuth } from './context/AuthContext';
import { Form } from './ui';
import { Rooms } from './pages/Rooms';
import { Stock } from './pages/Stock';
import { Dashboard } from './pages/Dashboard';
import { Alerts } from './pages/Alerts';
import { Admin } from './pages/Admin';
import './style.css';

const Brand = () => <strong className="logo"><span>❄</span> ColdWatch</strong>;

function Login() {
  const { user, login } = useAuth();
  if (user) return <Navigate to="/" replace />;
  return (
    <div className="login">
      <div className="signin">
        <Brand />
        <div>
          <small>OPERATOR PORTAL</small>
          <Form
            title="Welcome back"
            fields={[['username'], ['password', 'password']]}
            submitLabel="Sign in →"
            onSave={login}
          />
        </div>
        <small>COLD STORAGE</small>
      </div>
      <section>
        <small>MONITORING CONSOLE</small>
        <svg viewBox="0 0 240 200" role="img" aria-label="A smiling ice cube">
          <ellipse cx="120" cy="105" rx="112" ry="62" fill="none" stroke="#4f8089" />
          <g stroke="#0d2229" strokeWidth="4" strokeLinejoin="round">
            <path d="M65 62 L100 34 H185 L160 62 Z" fill="#fbf3e4" />
            <path d="M160 62 L185 34 V130 L160 165 Z" fill="#7fb0b8" />
            <rect x="65" y="62" width="95" height="103" rx="12" fill="#cfe6e4" />
          </g>
          <circle cx="93" cy="108" r="6" fill="#0d2229" />
          <circle cx="133" cy="108" r="6" fill="#0d2229" />
          <path d="M95 128 Q113 146 131 128" fill="none" stroke="#0d2229" strokeWidth="5" strokeLinecap="round" />
          <g fill="#f1d9a7" fontSize="26">
            <text x="18" y="55">✦</text>
            <text x="205" y="160">✦</text>
            <text x="202" y="45">✳</text>
          </g>
        </svg>
        <div>
          <h1>Know the weather risk before it reaches your stock.</h1>
          <p>Track outdoor warnings, storage rooms and stock in one place.</p>
        </div>
      </section>
    </div>
  );
}

function Layout() {
  const { user, logout } = useAuth(), { pathname } = useLocation();
  const links = [
    ['/', '▦ Dashboard'],
    ['/alerts', '⚠ Live alerts'],
    ['/rooms', '▤ Rooms & requirements'],
    ['/stock', '▣ Products & stock'],
    ...(user.role === 'Admin' ? [['/admin', '⚙ Admin']] : []),
  ];
  const here = links.find(l => l[0] === pathname)?.[1].slice(2);
  return (
    <div className="shell md:flex min-h-screen">
      <nav>
        <Brand />
        <small>WORKSPACE</small>
        {links.map(([to, t]) => <NavLink key={to} to={to} end>{t}</NavLink>)}
        <div className="who">
          <b>{user.role}</b>
          <button onClick={logout}>Sign out</button>
        </div>
      </nav>
      <main>
        <div className="crumb">
          <span>ColdWatch / {here}</span>
          {import.meta.env.VITE_MOCK === 'true' && <span className="pill">● DEMO MODE</span>}
        </div>
        <Outlet />
      </main>
    </div>
  );
}

createRoot(document.getElementById('root')).render(
  <AuthProvider>
    <BrowserRouter>
      <Routes>
        <Route path="/login" element={<Login />} />
        <Route element={<ProtectedRoute />}>
          <Route element={<Layout />}>
            <Route path="/" element={<Dashboard />} />
            <Route path="/rooms" element={<Rooms />} />
            <Route path="/stock" element={<Stock />} />
            <Route path="/alerts" element={<Alerts />} />
            <Route element={<ProtectedRoute allowedRoles={['Admin']} />}>
              <Route path="/admin" element={<Admin />} />
            </Route>
          </Route>
        </Route>
        <Route path="*" element={<Navigate to="/" />} />
      </Routes>
    </BrowserRouter>
  </AuthProvider>
);
