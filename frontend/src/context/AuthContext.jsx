import { createContext, useContext, useState } from 'react';
import { Navigate, Outlet } from 'react-router-dom';
import { api } from '../api/client';
const Ctx = createContext();
export const useAuth = () => useContext(Ctx);
function decode(token) {
  try {
    const c = JSON.parse(atob(token.split('.')[1].replace(/-/g, '+').replace(/_/g, '/')));
    if (c.exp && c.exp * 1000 < Date.now()) return null;
    return { role: c.role || c['http://schemas.microsoft.com/ws/2008/06/identity/claims/role'] };
  } catch { return null; }
}
export function AuthProvider({ children }) {
  const [token, setToken] = useState(localStorage.token);
  const login = async values => { const { data } = await api.post('/auth/login', values); localStorage.token = data.token; setToken(data.token); };
  const logout = () => { localStorage.clear(); setToken(); };
  return <Ctx.Provider value={{ user: token ? decode(token) : null, login, logout }}>{children}</Ctx.Provider>;
}
export function ProtectedRoute({ allowedRoles }) {
  const { user } = useAuth();
  if (!user) return <Navigate to="/login" replace />;
  return !allowedRoles || allowedRoles.includes(user.role) ? <Outlet /> : <Navigate to="/" replace />;
}
