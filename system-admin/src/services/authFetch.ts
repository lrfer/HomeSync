import { tryRefreshToken, syncPermissionsPost403 } from './authRefresh';

const API_BASE = import.meta.env.VITE_API_BASE_URL || 'http://localhost:5000/api/v1';

export { API_BASE };

let pendingRetries: Array<() => void> = [];
let isRefreshing = false;

export async function authFetch(
  input: string,
  init?: RequestInit
): Promise<Response> {
  const token = localStorage.getItem('system_admin_token');

  if (!token) {
    return fetch(input, init);
  }

  const headers = new Headers(init?.headers);
  if (!headers.has('Authorization')) {
    headers.set('Authorization', `Bearer ${token}`);
  }

  const response = await fetch(input, { ...init, headers });

  if (response.status === 403) {
    try {
      await syncPermissionsPost403(
        API_BASE,
        'system_admin_user',
        { jwtKey: 'system_admin_token', refreshKey: 'system_admin_refresh_token' },
        async (base, url, cfg) => {
          const t = await tryRefreshToken(base, { jwtKey: 'system_admin_token', refreshKey: 'system_admin_refresh_token' });
          if (!t) return null;
          const h = new Headers(cfg?.headers);
          h.set('Authorization', `Bearer ${t}`);
          return fetch(url, { ...cfg, headers: h });
        },
        () => {
          localStorage.removeItem('system_admin_token');
          localStorage.removeItem('system_admin_refresh_token');
          window.dispatchEvent(new CustomEvent('auth:expired'));
          return new Error('Sessão expirada. Por favor, faça login novamente.');
        }
      );
    } catch (err) {
      console.error('Erro ao syncar permissoes pos 403:', err);
    }
    return response;
  }

  if (response.status !== 401) return response;

  const refreshToken = localStorage.getItem('system_admin_refresh_token');
  if (!refreshToken) {
    window.dispatchEvent(new CustomEvent('auth:expired'));
    return response;
  }

  if (isRefreshing) {
    return new Promise<Response>(resolve => {
      pendingRetries.push(() => {
        const newToken = localStorage.getItem('system_admin_token');
        const retryHeaders = new Headers(init?.headers);
        retryHeaders.set('Authorization', `Bearer ${newToken}`);
        resolve(fetch(input, { ...init, headers: retryHeaders }));
      });
    });
  }

  isRefreshing = true;
  try {
    const newToken = await tryRefreshToken(API_BASE, {
      jwtKey: 'system_admin_token',
      refreshKey: 'system_admin_refresh_token'
    });

    if (newToken) {
      pendingRetries.forEach(cb => cb());
      pendingRetries = [];

      const retryHeaders = new Headers(init?.headers);
      retryHeaders.set('Authorization', `Bearer ${newToken}`);
      return fetch(input, { ...init, headers: retryHeaders });
    } else {
      localStorage.removeItem('system_admin_token');
      localStorage.removeItem('system_admin_refresh_token');
      pendingRetries = [];
      window.dispatchEvent(new CustomEvent('auth:expired'));
      return response;
    }
  } finally {
    isRefreshing = false;
  }
}
