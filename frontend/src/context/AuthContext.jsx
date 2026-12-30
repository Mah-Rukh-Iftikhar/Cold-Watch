import { createContext, useContext, useEffect, useState } from 'react';
import { Navigate, Outlet } from 'react-router-dom';
import { api } from '../api/client';
const Ctx = createContext();
export const useAuth = () => useContext(Ctx);
function decode(token) {
  try {
    const b64 = token.split('.')[1].replace(/-/g, '+').replace(/_/g, '/');
    const c = JSON.parse(atob(b64.padEnd(b64.length + (4 - (b64.length % 4)) % 4, '=')));
    if (c.exp && c.exp * 1000 < Date.now()) return null;
    return { role: c.role || c['http://schemas.microsoft.com/ws/2008/06/identity/claims/role'] };
  } catch { return null; }
}
export function AuthProvider({ children }) {
  const [token, setToken] = useState(() => localStorage.getItem('token') || undefined);
  const user = token ? decode(token) : null;
  useEffect(() => {
    if (token && !user) {
      localStorage.removeItem('token');
      setToken(undefined);
    }
  }, [token, user]);
  const login = async values => { const { data } = await api.post('/auth/login', values); localStorage.token = data.token; setToken(data.token); };
  const logout = () => { localStorage.removeItem('token'); setToken(undefined); };
  return <Ctx.Provider value={{ user, login, logout }}>{children}</Ctx.Provider>;
}
export function ProtectedRoute({ allowedRoles }) {
  const { user } = useAuth();
  if (!user) return <Navigate to="/login" replace />;
  return !allowedRoles || allowedRoles.includes(user.role) ? <Outlet /> : <Navigate to="/" replace />;
}
