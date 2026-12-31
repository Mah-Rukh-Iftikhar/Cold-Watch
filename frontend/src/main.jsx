import { useEffect, useState } from 'react';
import { createRoot } from 'react-dom/client';
import { BrowserRouter, Routes, Route, NavLink, Navigate, Outlet } from 'react-router-dom';
import { AuthProvider, ProtectedRoute, useAuth } from './context/AuthContext';
import { Rooms } from './pages/Rooms';
import { Stock } from './pages/Stock';
import { Dashboard } from './pages/Dashboard';
import { Alerts } from './pages/Alerts';
import { Admin } from './pages/Admin';
import './style.css';

const Brand = ({ className = '' }) => <strong className={`logo ${className}`}><span>❄</span> ColdWatch</strong>;

const isMock = import.meta.env.VITE_MOCK === 'true';

function Login() {
  const { user, login } = useAuth();
  const [username, setUsername] = useState('');
  const [password, setPassword] = useState('');
  const [showPassword, setShowPassword] = useState(false);
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);

  if (user) return <Navigate to="/" replace />;

  async function handleSubmit(e) {
    e.preventDefault();
    setError('');
    setBusy(true);
    try {
      await login({ username: username.trim(), password });
    } catch (err) {
      setError(err.message || 'Sign in failed.');
      setBusy(false);
    }
  }

  function fillDemoRole(roleName) {
    setUsername(roleName);
    setPassword('demo1234');
    setError('');
  }

  return (
    <div className="login-page">
      <div className="login-left">
        <div className="login-brand-row">
          <Brand className="login-logo" />
          {isMock && <span className="pill login-demo-pill">● DEMO MODE</span>}
        </div>

        <div className="login-card">
          <small className="login-kicker">COLD STORAGE OPERATIONS</small>
          <h1 className="login-title">Sign in to ColdWatch</h1>
          <p className="login-subtitle">Monitor outdoor weather risk, room limits and stock movements.</p>

          <form className="login-form" onSubmit={handleSubmit}>
            <div className="login-field">
              <label htmlFor="login-username">Username</label>
              <input
                id="login-username"
                name="username"
                type="text"
                autoComplete="username"
                autoFocus
                placeholder="Enter your username"
                value={username}
                onChange={e => setUsername(e.target.value)}
                required
              />
            </div>

            <div className="login-field">
              <label htmlFor="login-password">Password</label>
              <div className="password-wrap">
                <input
                  id="login-password"
                  name="password"
                  type={showPassword ? 'text' : 'password'}
                  autoComplete="current-password"
                  placeholder="Enter your password"
                  value={password}
                  onChange={e => setPassword(e.target.value)}
                  required
                />
                <button
                  type="button"
                  className="password-toggle"
                  onClick={() => setShowPassword(v => !v)}
                  aria-label={showPassword ? 'Hide password' : 'Show password'}
                >
                  {showPassword ? 'Hide' : 'Show'}
                </button>
              </div>
            </div>

            {error && <p role="alert" className="login-error">{error}</p>}

            <button type="submit" className="login-submit" disabled={busy}>
              {busy ? 'Signing in…' : 'Sign in →'}
            </button>
          </form>

          {isMock && (
            <div className="login-demo-box">
              <small className="login-demo-label">QUICK DEMO ACCESS</small>
              <div className="login-demo-roles">
                {['admin', 'regionalmanager', 'operator'].map(roleName => (
                  <button
                    key={roleName}
                    type="button"
                    className="login-role-chip"
                    onClick={() => fillDemoRole(roleName)}
                  >
                    {roleName === 'regionalmanager' ? 'Regional Manager' : roleName[0].toUpperCase() + roleName.slice(1)}
                  </button>
                ))}
              </div>
            </div>
          )}
        </div>

        <p className="login-footer">Secured with JWT role and site access control.</p>
      </div>

      <section className="login-right" aria-label="Platform highlights">
        <div className="login-right-content">
          <small className="login-right-kicker">WEATHER RISK &amp; INVENTORY</small>
          <h2 className="login-right-heading">Know the weather risk before it reaches your stock.</h2>
          <p className="login-right-copy">
            ColdWatch tracks outdoor forecast and observation risks against each room&apos;s rated limits, paired with an append only stock ledger.
          </p>

          <div className="login-highlights">
            <div className="login-highlight-card">
              <span className="login-highlight-dot critical" />
              <div>
                <strong>Outdoor risk proxy</strong>
                <p>City level Open-Meteo forecasts evaluated against versioned ambient ratings.</p>
              </div>
            </div>
            <div className="login-highlight-card">
              <span className="login-highlight-dot safe" />
              <div>
                <strong>Append only stock ledger</strong>
                <p>Balances derived from movements with compatibility and capacity guards.</p>
              </div>
            </div>
            <div className="login-highlight-card">
              <span className="login-highlight-dot warn" />
              <div>
                <strong>3 month audit trail</strong>
                <p>Alert snapshots preserve rule thresholds, readings and acknowledgements.</p>
              </div>
            </div>
          </div>
        </div>
      </section>
    </div>
  );
}

function Layout() {
  const { user, logout } = useAuth();
  const [menuOpen, setMenuOpen] = useState(false);
  const [theme, setTheme] = useState(() => localStorage.getItem('theme') || 'dark');

  useEffect(() => {
    document.documentElement.dataset.theme = theme;
    localStorage.setItem('theme', theme);
  }, [theme]);

  const toggleTheme = () => setTheme(t => (t === 'dark' ? 'light' : 'dark'));

  const links = [
    ['/', '▦', 'Dashboard'],
    ['/alerts', '⚠', 'Live alerts'],
    ['/rooms', '▤', 'Rooms & requirements'],
    ['/stock', '▣', 'Products & stock'],
    ...(user.role === 'Admin' ? [['/admin', '⚙', 'Admin']] : []),
  ];
  const roleLabel = user.role === 'RegionalManager' ? 'Regional Manager' : user.role;

  return (
    <div className="shell">
      <nav className="sidebar">
        <div className="sidebar-top">
          <Brand />
          <button
            type="button"
            className="mobile-menu-btn"
            onClick={() => setMenuOpen(o => !o)}
            aria-expanded={menuOpen}
          >
            {menuOpen ? 'Close' : 'Menu'}
          </button>
        </div>

        <div className={`nav-links ${menuOpen ? 'open' : ''}`}>
          <small className="nav-section-label">WORKSPACE</small>
          {links.map(([to, icon, text]) => (
            <NavLink
              key={to}
              to={to}
              end
              className={({ isActive }) => `nav-link ${isActive ? 'active' : ''}`}
              onClick={() => setMenuOpen(false)}
            >
              <span className="nav-icon" aria-hidden="true">{icon}</span>
              <span>{text}</span>
            </NavLink>
          ))}
        </div>

        <div className={`who ${menuOpen ? 'open' : ''}`}>
          <div className="who-info">
            <span className="who-avatar" aria-hidden="true">{user.role[0]}</span>
            <div className="min-w-0">
              <span className="who-role">{roleLabel}</span>
              <span className="who-sub">Signed in</span>
            </div>
          </div>
          <button type="button" className="signout-btn" onClick={logout}>Sign out</button>
        </div>
        <button type="button" className="theme-toggle" onClick={toggleTheme} aria-label="Toggle color theme">
          {theme === 'dark' ? '☀ Light mode' : '☾ Dark mode'}
        </button>
      </nav>

      <div className="main-area">
        <main className="page-body">
          <Outlet />
        </main>
      </div>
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
