import axios from 'axios';
import { mock } from '../mock';
export const api = axios.create({ baseURL: (import.meta.env.VITE_API_URL || 'http://localhost:5057') + '/api/v1',
  ...(import.meta.env.VITE_MOCK === 'true' && { adapter: mock }) });
api.interceptors.request.use(c => { const t = localStorage.token; if (t) c.headers.Authorization = `Bearer ${t}`; return c; });
api.interceptors.response.use(r => r, e => {
  if (e.response?.status === 401 && !e.config?.url?.includes('login')) { localStorage.removeItem('token'); location.href = '/login'; }
  const p = e.response?.data;
  e.message = Object.values(p?.errors || {}).flat().join(' ') || p?.detail || p?.title || 'Cannot reach the server.';
  return Promise.reject(e);
});
export const list = d => d?.items || d || [];
