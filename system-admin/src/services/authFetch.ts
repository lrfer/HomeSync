/**
 * authFetch — wrapper autenticado para fetch no painel system-admin.
 *
 * Substitui o antigo monkeypatch de window.fetch, centralizando:
 *  - Injeção automática do header Authorization com o JWT armazenado
 *  - Refresh automático do access token ao receber 401 (token expirado)
 *  - Fila de retentativas pendentes enquanto o refresh está em andamento
 *  - Disparo de 'auth:expired' quando o refresh token também é inválido
 */

const API_BASE = import.meta.env.VITE_API_BASE_URL || 'http://localhost:5000/api/v1';

export { API_BASE };

let isRefreshing = false;
let pendingRetries: Array<() => void> = [];

export async function authFetch(
  input: string,
  init?: RequestInit
): Promise<Response> {
  const token = localStorage.getItem('system_admin_token');

  // Requisições sem token (ex: login) passam diretamente
  if (!token) {
    return fetch(input, init);
  }

  const headers = new Headers(init?.headers);
  if (!headers.has('Authorization')) {
    headers.set('Authorization', `Bearer ${token}`);
  }

  const response = await fetch(input, { ...init, headers });

  // Resposta ok ou erro não relacionado a auth — retorna diretamente
  if (response.status !== 401) return response;

  // Token expirado — tentar refresh
  const refreshToken = localStorage.getItem('system_admin_refresh_token');
  if (!refreshToken) {
    window.dispatchEvent(new CustomEvent('auth:expired'));
    return response;
  }

  // Se já há um refresh em andamento, enfileirar a retentativa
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
    const refreshRes = await fetch(`${API_BASE}/auth/refresh`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ refreshToken })
    });

    if (refreshRes.ok) {
      const data = await refreshRes.json();
      localStorage.setItem('system_admin_token', data.token);
      localStorage.setItem('system_admin_refresh_token', data.refreshToken);

      // Liberar todas as retentativas pendentes com o novo token
      pendingRetries.forEach(cb => cb());
      pendingRetries = [];

      // Repetir a requisição original com o novo token
      const retryHeaders = new Headers(init?.headers);
      retryHeaders.set('Authorization', `Bearer ${data.token}`);
      return fetch(input, { ...init, headers: retryHeaders });
    } else {
      // Refresh falhou — sessão encerrada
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
