import { isOnline, setLocalRecipes, setLocalPantry, setLocalShopping } from '../offlineSync';
import { sendLog } from '../logger';
import { isCapacitor } from '../../utils/platform';
import i18n from '../../i18n';
import { handleOfflineMutation, getOfflineFallback } from './offlineInterceptor';

export function getApiBase(): string {
  const envApiBase = import.meta.env.VITE_API_BASE_URL as string | undefined;
  
  if (typeof window !== 'undefined' && !isCapacitor()) {
    if (envApiBase && envApiBase.includes('ngrok-free.app')) {
      const currentHost = window.location.hostname;
      if (!envApiBase.includes(currentHost)) {
        return '/api/v1';
      }
    }
  }

  return envApiBase || '/api/v1';
}

export interface CustomRequestInit extends Omit<RequestInit, 'body'> {
  body?: any;
}

export function logApiError(level: 'Info' | 'Warning' | 'Error' | 'Fatal', message: string, endpoint: string, method: string): void {
  const source: string = isCapacitor() ? 'Frontend-Mobile' : 'Frontend-Web';
  let userId = '';
  let userEmail = '';
  try {
    const u = localStorage.getItem('currentUser');
    if (u) { const user = JSON.parse(u); userId = user.id || ''; userEmail = user.email || ''; }
  } catch { /* ignore error reading from localstorage */ }
  sendLog({ level, source, message, userId, userEmail, userAgent: navigator.userAgent, requestPath: endpoint, requestMethod: method }).catch(() => {});
}

let _refreshPromise: Promise<string | null> | null = null;

export async function tryRefreshToken(): Promise<string | null> {
  if (_refreshPromise) return _refreshPromise;
  const refreshToken = localStorage.getItem('refreshToken');
  if (!refreshToken) return null;
  _refreshPromise = fetch(`${getApiBase()}/auth/refresh`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ refreshToken })
  }).then(async res => {
    if (!res.ok) return null;
    const data = await res.json();
    if (data.token) {
      localStorage.setItem('jwtToken', data.token);
      if (data.refreshToken) localStorage.setItem('refreshToken', data.refreshToken);
      return data.token as string;
    }
    return null;
  }).catch(() => null).finally(() => { _refreshPromise = null; });
  return _refreshPromise;
}

export async function request<T = any>(endpoint: string, options: CustomRequestInit = {}): Promise<T> {
  const method = options.method || 'GET';
  const isMutation = method !== 'GET';

  if (!isOnline()) {
    if (isMutation) {
      return await handleOfflineMutation(endpoint, method, options.body);
    } else {
      return await getOfflineFallback(endpoint);
    }
  }

  const apiBase = getApiBase();
  const url = `${apiBase}${endpoint}`;
  
  const headers: Record<string, string> = { 
    'ngrok-skip-browser-warning': 'true',
    ...(options.headers as Record<string, string>)
  };

  const token = localStorage.getItem('jwtToken');
  if (token) {
    headers['Authorization'] = `Bearer ${token}`;
  }

  if (!(options.body instanceof FormData)) {
    headers['Content-Type'] = 'application/json';
  }

  const config: RequestInit = {
    ...options,
    headers,
  } as RequestInit;

  if (config.body && typeof config.body === 'object' && !(config.body instanceof FormData)) {
    config.body = JSON.stringify(config.body);
  }

  let response: Response;
  try {
    response = await fetch(url, config);
  } catch (fetchErr) {
    logApiError('Error', `Falha na conexão com o back end: ${(fetchErr as any)?.message || fetchErr || 'Erro de rede'} ao acessar ${method} ${endpoint}`, endpoint, method);

    window.dispatchEvent(new CustomEvent('backend-status-changed', { detail: { available: false } }));
    if (isMutation) {
      return await handleOfflineMutation(endpoint, method, options.body);
    } else {
      try { return await getOfflineFallback(endpoint); } catch { throw fetchErr; }
    }
  }

  const allowedTabsHeader = response.headers.get('X-User-Allowed-Tabs');
  const roleHeader = response.headers.get('X-User-Role');
  if (allowedTabsHeader && roleHeader) {
    try {
      const u = localStorage.getItem('currentUser');
      if (u) {
        const currentUser = JSON.parse(u);
        const nextTabs = allowedTabsHeader.split(',').filter(Boolean);
        const currentAllowed = currentUser.allowedTabs || [];
        const permsChanged = currentAllowed.length !== nextTabs.length || !currentAllowed.every((val: string) => nextTabs.includes(val));
        const roleChanged = currentUser.role !== roleHeader;

        if (permsChanged || roleChanged) {
          const updatedUser = { ...currentUser, allowedTabs: nextTabs, role: roleHeader };
          localStorage.setItem('currentUser', JSON.stringify(updatedUser));
          window.dispatchEvent(new Event('user-permissions-changed'));
        }
      }
    } catch (err) {
      logApiError('Error', `Erro ao sincronizar permissões via cabeçalhos: ${(err as any)?.message || err}`, '/permissions', 'GET');
    }
  }

  if (!response.ok) {
    if (response.status === 401) {
      const newToken = await tryRefreshToken();
      if (newToken) {
        const retryResponse = await fetch(url, {
          ...config,
          headers: { ...headers, 'Authorization': `Bearer ${newToken}` }
        });
        if (retryResponse.ok) {
          if (retryResponse.status === 204) return null as any;
          return await retryResponse.json();
        }
      }
      localStorage.removeItem('currentUser');
      localStorage.removeItem('jwtToken');
      localStorage.removeItem('refreshToken');
      localStorage.removeItem('activeProfileId');
      window.dispatchEvent(new Event('unauthorized-logout'));
      throw new Error('Sessão expirada. Por favor, faça login novamente.');
    }
    if ([502, 503, 504].includes(response.status) && !isMutation) {
      window.dispatchEvent(new CustomEvent('backend-status-changed', { detail: { available: false } }));
      try { return await getOfflineFallback(endpoint); } catch { /* sem cache, continua para throw */ }
    }
    if (response.status === 403) {
      try {
        const u = localStorage.getItem('currentUser');
        if (u) {
          const currentUser = JSON.parse(u);
          const permHeaders: Record<string, string> = { 'ngrok-skip-browser-warning': 'true' };
          const currentToken = localStorage.getItem('jwtToken');
          if (currentToken) permHeaders['Authorization'] = `Bearer ${currentToken}`;
          const updated = await fetch(`${apiBase}/auth/user/${currentUser.id}`, {
            headers: permHeaders
          }).then(r => r.json());
          if (updated && updated.allowedTabs) {
            localStorage.setItem('currentUser', JSON.stringify(updated));
            window.dispatchEvent(new Event('user-permissions-changed'));
          }
        }
      } catch (err) {
        logApiError('Error', `Erro ao atualizar permissões localmente após 403: ${(err as any)?.message || err}`, '/permissions', 'GET');
      }
      throw new Error('Acesso negado: você não tem permissão para acessar esta funcionalidade.');
    }
    let errorMsg = `Erro no servidor (HTTP ${response.status})`;
    const responseClone = response.clone();
    try {
      const errorData = await response.json();
      errorMsg = errorData.message || errorData.detail || errorData.title || errorMsg;
      if (errorMsg.startsWith('error.')) {
        const keyParts = errorMsg.split(':');
        const rawKey = keyParts[0];
        errorMsg = i18n.t(rawKey, { ns: 'common', defaultValue: errorMsg });
      }
    } catch {
      const text = await responseClone.text().catch(() => "");
      const lowerText = text.toLowerCase();
      if (lowerText.includes("<!doctype") || lowerText.includes("<html") || lowerText.includes("ngrok")) {
        errorMsg = "O servidor retornou uma resposta inválida (HTML). Verifique se o ngrok está ativo e se a URL da API está correta.";
      }
    }

    if (response.status !== 404) {
      logApiError('Error', `Erro HTTP ${response.status} em ${method} ${endpoint}: ${errorMsg}`, endpoint, method);
    }
    throw new Error(errorMsg);
  }

  if (response.status === 204) return null as any;

  let result;
  const responseCloneForJson = response.clone();
  try {
    result = await response.json();
  } catch (jsonErr: any) {
    const text = await responseCloneForJson.text().catch(() => "");
    const lowerText = text.toLowerCase();
    let errorMsg = `Falha ao ler dados da resposta: ${jsonErr.message}`;
    if (lowerText.includes("<!doctype") || lowerText.includes("<html") || lowerText.includes("ngrok")) {
      errorMsg = "O servidor retornou uma resposta inválida (HTML). Verifique se o ngrok está ativo e se a URL da API está correta.";
    }

    logApiError('Error', `Erro de parsing na resposta de ${method} ${endpoint}: ${errorMsg}`, endpoint, method);
    throw new Error(errorMsg, { cause: jsonErr });
  }

  if (method === 'GET') {
    const cleanEndpoint = endpoint.split('?')[0];
    if (cleanEndpoint === '/recipes') {
      await setLocalRecipes(result);
    } else if (cleanEndpoint === '/pantry') {
      await setLocalPantry(result);
    } else if (cleanEndpoint === '/shopping') {
      await setLocalShopping(result);
    }
  }

  return result;
}
