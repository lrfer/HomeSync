import { isOnline, setLocalRecipes, setLocalPantry, setLocalShopping, clearAllOfflineData, clearOfflineCaches } from '../offlineSync';
import { sendLog } from '../logger';
import { isCapacitor } from '../../utils/platform';
import i18n from '../../i18n';
import { handleOfflineMutation, getOfflineFallback } from './offlineInterceptor';
import { tryRefreshToken, syncPermissionsPost403 } from './authRefresh';

// Tempo máximo de espera por uma resposta do back-end antes de degradar para offline.
const REQUEST_TIMEOUT_MS = 12000;

// OCR multimodal (Gemini) tem orçamento de 30s + retries no backend — o timeout default de 12s
// abortava a request no meio e o abort virava mutação offline (item-lixo, R19-A2/B1).
export const OCR_TIMEOUT_MS = 60000;

// Gera um AbortSignal que aborta após `ms`. Cada chamada retorna um signal NOVO
// (o timer conta a partir daqui) — importante para não reusar em retries um signal
// que já está em contagem/abortado. jsdom/testes não têm AbortSignal.timeout → undefined.
export function makeTimeoutSignal(ms: number = REQUEST_TIMEOUT_MS): AbortSignal | undefined {
  return typeof AbortSignal !== 'undefined' && typeof AbortSignal.timeout === 'function'
    ? AbortSignal.timeout(ms)
    : undefined;
}

declare global {
  // Injetado pelo `define` do vite.config.ts em build e dev. Lido daqui (e não de
  // `import.meta.env`) porque o Jest/ts-jest não suporta `import.meta` em CommonJS e as suítes
  // que importam a API nem chegavam a rodar.
  // eslint-disable-next-line no-var
  var __HOMESYNC_API_BASE__: string | undefined;
}

export function getApiBase(): string {
  const envApiBase = (globalThis.__HOMESYNC_API_BASE__
    || (typeof process !== 'undefined' ? process.env?.VITE_API_BASE_URL : undefined)) as string | undefined;
  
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
  // R22-F6: falha do PRÓPRIO endpoint de log não pode gerar outro log — seria amplificação
  // (um backend instável dobrava o volume de requests) e, no limite, recursão.
  if (endpoint.startsWith('/logs/')) return;

  const source: string = isCapacitor() ? 'Frontend-Mobile' : 'Frontend-Web';
  // R22-S14: userEmail saiu — ia em texto plano para a tabela de logs do painel admin.
  let userId = '';
  try {
    const u = localStorage.getItem('currentUser');
    if (u) userId = JSON.parse(u).id || '';
  } catch { /* ignore error reading from localstorage */ }
  sendLog({ level, source, message, userId, userAgent: navigator.userAgent, requestPath: endpoint, requestMethod: method }).catch(() => {});
}

export function buildHeaders(options: CustomRequestInit, token: string | null): Record<string, string> {
  const headers: Record<string, string> = { 
    'ngrok-skip-browser-warning': 'true',
    ...(options.headers as Record<string, string>)
  };

  if (token) {
    headers['Authorization'] = `Bearer ${token}`;
  }

  if (!(options.body instanceof FormData)) {
    headers['Content-Type'] = 'application/json';
  }

  return headers;
}

export function syncPermissionsFromHeaders(allowedTabsHeader: string | null, roleHeader: string | null): void {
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
}

// Erro de API que carrega o status HTTP — o replay offline classifica permanência (4xx) por
// código numérico, não por substring da mensagem (que é sobrescrita pelo corpo do servidor). R20-F2.
export interface ApiError extends Error {
  status?: number;
  errors?: Record<string, string[]>;
}

function makeApiError(message: string, status: number, cause?: unknown, errors?: Record<string, string[]>): ApiError {
  const err = new Error(message) as ApiError;
  err.status = status;
  if (errors) err.errors = errors;
  if (cause !== undefined) (err as { cause?: unknown }).cause = cause;
  return err;
}

export async function mapErrorResponse(response: Response, endpoint: string, method: string): Promise<Error> {
  let errorMsg = `Erro no servidor (HTTP ${response.status})`;
  const responseClone = response.clone();

  if (response.status === 409) {
    window.dispatchEvent(new CustomEvent('concurrency-conflict'));
    return makeApiError('Base de dados atualizada por outro dispositivo. Recarregando dados...', 409);
  }

  let fieldErrors: Record<string, string[]> | undefined;

  try {
    const errorData = await response.json();
    errorMsg = errorData.message || errorData.detail || errorData.title || errorMsg;
    if (errorMsg.startsWith('error.')) {
      const keyParts = errorMsg.split(':');
      const rawKey = keyParts[0];
      errorMsg = i18n.t(rawKey, { ns: 'common', defaultValue: errorMsg });
    }

    if (errorData.errors && typeof errorData.errors === 'object') {
      fieldErrors = {};
      for (const [field, messages] of Object.entries(errorData.errors)) {
        if (Array.isArray(messages)) {
          fieldErrors[field] = messages.map(msg => {
            if (typeof msg === 'string' && msg.startsWith('error.')) {
              const keyParts = msg.split(':');
              return i18n.t(keyParts[0], { ns: 'common', defaultValue: msg });
            }
            return msg;
          });
        }
      }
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
  return makeApiError(errorMsg, response.status, undefined, fieldErrors);
}

export async function cacheGetResult(endpoint: string, result: any): Promise<void> {
  const cleanEndpoint = endpoint.split('?')[0];
  if (cleanEndpoint === '/recipes') {
    await setLocalRecipes(result);
  } else if (cleanEndpoint === '/pantry') {
    await setLocalPantry(result);
  } else if (cleanEndpoint === '/shopping') {
    await setLocalShopping(result);
  }
}

const etagCache = new Map<string, string>();
const memoryCache = new Map<string, any>();

// Os caches são chaveados só por endpoint — dados de um usuário/perfil NÃO podem vazar para o
// próximo na mesma sessão de página (R19-A5). Chamado no logout e na troca de usuário/perfil.
export function clearApiCaches(): void {
  etagCache.clear();
  memoryCache.clear();
}

/**
 * Revoga no servidor, best-effort.
 *
 * `fetch` cru de propósito, NÃO `request()`: sem rede, `request()` degrada para o interceptor
 * offline e a revogação simplesmente não acontecia — o refresh token seguia válido por 30 dias.
 * `keepalive` deixa a requisição terminar mesmo se a aba estiver fechando.
 */
function revokeRefreshToken(refreshToken: string): void {
  Promise.resolve()
    .then(() => fetch(`${getApiBase()}/auth/logout`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json', 'ngrok-skip-browser-warning': 'true' },
      body: JSON.stringify({ refreshToken }),
      keepalive: true,
    }))
    .catch(() => { /* a sessão local termina de qualquer forma */ });
}

/**
 * Por que a sessão terminou:
 * - `logout`: o usuário saiu. Pode ser outra pessoa pegando o tablet da casa — tudo que o
 *   dispositivo guarda sai, inclusive alterações offline ainda não sincronizadas.
 * - `expired`: o servidor recusou a sessão (401 sem refresh possível). Quase sempre é a MESMA
 *   pessoa, que vai logar de novo: a fila offline dela é preservada (cada ação carrega o dono,
 *   então nunca sobe com o token de outro usuário).
 */
export type SessionEndReason = 'logout' | 'expired';

/**
 * Encerra a sessão — ÚNICO ponto que faz isso.
 *
 * R23-F1: existiam dois "logouts" com semânticas diferentes. O do botão revogava o refresh token
 * e limpava o IndexedDB; o do 401 (`clearSessionAndLogout`) não fazia nenhum dos dois. Os dois
 * agora passam por aqui e só diferem no que o motivo justifica: preservar ou não a fila.
 */
export function endSession(reason: SessionEndReason): void {
  const refreshToken = localStorage.getItem('refreshToken');
  if (refreshToken) {
    revokeRefreshToken(refreshToken);
  }

  localStorage.removeItem('currentUser');
  localStorage.removeItem('jwtToken');
  localStorage.removeItem('jwtToken:refreshedAt');
  localStorage.removeItem('refreshToken');
  localStorage.removeItem('activeProfileId');
  clearApiCaches();

  // Os caches (receitas/despensa/compras/tags) são dado da família em repouso: saem sempre.
  void (reason === 'logout' ? clearAllOfflineData() : clearOfflineCaches());
}


export function clearSessionAndLogout(): Error {
  endSession('expired');
  window.dispatchEvent(new Event('unauthorized-logout'));

  // R22-F5: este Error saía SEM `.status`, então `isPermanentError` (offlineSync) caía no
  // fallback por substring — que procura "HTTP 4" nesta mensagem e nunca acha. Resultado: a ação
  // que tomou 401 no replay era classificada como transitória e ficava na fila PARA SEMPRE,
  // retentando a cada boot. Com o status anexado, ela é descartada como o 4xx que é.
  return makeApiError('Sessão expirada. Por favor, faça login novamente.', 401);
}

export async function handleAuthRefresh(apiBase: string, url: string, config: RequestInit): Promise<Response | null> {
  const newToken = await tryRefreshToken(apiBase, { jwtKey: 'jwtToken', refreshKey: 'refreshToken' });
  if (newToken) {
    const retryHeaders = new Headers(config.headers);
    retryHeaders.set('Authorization', `Bearer ${newToken}`);
    // Signal FRESCO: o `config.signal` original já pode ter esgotado/abortado seu timeout
    // (request lenta + round-trip de refresh) → reusá-lo abortaria o retry na hora.
    return fetch(url, { ...config, headers: retryHeaders, signal: makeTimeoutSignal() });
  }
  return null;
}

// Cap simples de tamanho: descarta a entrada mais antiga (Map preserva ordem de inserção).
const MAX_CACHE_ENTRIES = 100;
function setCachedResponse(endpoint: string, etag: string, result: any): void {
  if (!etagCache.has(endpoint) && etagCache.size >= MAX_CACHE_ENTRIES) {
    const oldest = etagCache.keys().next().value as string;
    etagCache.delete(oldest);
    memoryCache.delete(oldest);
  }
  etagCache.set(endpoint, etag);
  memoryCache.set(endpoint, result);
}

export async function request<T = any>(endpoint: string, options: CustomRequestInit = {}): Promise<T> {
  const method = options.method || 'GET';
  const isMutation = method !== 'GET';

  // Item criado offline e ainda NÃO sincronizado: o servidor não conhece esse id (o guard de
  // GUID responde 400, e o replay classificaria 400 como permanente e DESCARTARIA a alteração).
  // Aplica localmente e enfileira — o replay remapeia o temp_ para o id real assim que o CREATE
  // sincronizar (R20-F1). Vale mesmo estando online.
  if (isMutation && /\/temp_[^/?]*/.test(endpoint)) {
    return await handleOfflineMutation(endpoint, method, options.body);
  }

  if (!isOnline()) {
    if (isMutation) {
      return await handleOfflineMutation(endpoint, method, options.body);
    } else {
      return await getOfflineFallback(endpoint);
    }
  }

  const apiBase = getApiBase();
  const url = `${apiBase}${endpoint}`;
  
  const token = localStorage.getItem('jwtToken');
  const headers = buildHeaders(options, token);

  if (method === 'GET' && etagCache.has(endpoint)) {
    headers['If-None-Match'] = etagCache.get(endpoint)!;
  }

  const config: RequestInit = {
    ...options,
    headers,
    // Timeout para o back-end não pendurar a UI: se demorar demais (rede ruim/ngrok lento),
    // a request aborta e caímos no fallback offline em vez de ficar em loading infinito.
    // (jsdom/testes não têm AbortSignal.timeout — degrada para sem-timeout nesse ambiente.)
    signal: options.signal ?? makeTimeoutSignal(),
  } as RequestInit;

  if (config.body && typeof config.body === 'object' && !(config.body instanceof FormData)) {
    config.body = JSON.stringify(config.body);
  }

  let response: Response;
  try {
    response = await fetch(url, config);
  } catch (fetchErr) {
    // AbortError (timeout) ou falha de rede: degrada para offline sem poluir o log com ruído de timeout.
    logApiError('Warning', `Back-end indisponível/lento (${(fetchErr as any)?.name || 'erro de rede'}) em ${method} ${endpoint} — usando dados offline.`, endpoint, method);
    window.dispatchEvent(new CustomEvent('backend-status-changed', { detail: { available: false } }));
    if (isMutation) {
      return await handleOfflineMutation(endpoint, method, options.body);
    } else {
      try { return await getOfflineFallback(endpoint); } catch { throw fetchErr; }
    }
  }

  syncPermissionsFromHeaders(response.headers.get('X-User-Allowed-Tabs'), response.headers.get('X-User-Role'));

  if (response.status === 304 && method === 'GET') {
    return memoryCache.get(endpoint) as T;
  }

  if (!response.ok) {
    if (response.status === 401) {
      const cleanEndpoint = endpoint.split('?')[0].toLowerCase();
      if (cleanEndpoint === '/auth/login' || cleanEndpoint === '/auth/verify-totp' || cleanEndpoint === '/auth/register') {
        throw await mapErrorResponse(response, endpoint, method);
      }

      const retryResponse = await handleAuthRefresh(apiBase, url, config);
      if (retryResponse && retryResponse.ok) {
        if (retryResponse.status === 204) return null as any;
        const retryResult = await retryResponse.json();
        if (method === 'GET') await cacheGetResult(endpoint, retryResult);
        return retryResult;
      }
      throw clearSessionAndLogout();
    }
    if ([502, 503, 504].includes(response.status) && !isMutation) {
      window.dispatchEvent(new CustomEvent('backend-status-changed', { detail: { available: false } }));
      try { return await getOfflineFallback(endpoint); } catch { /* sem cache, continua para throw */ }
    }
    if (response.status === 403) {
      try {
        await syncPermissionsPost403(apiBase, 'currentUser', { jwtKey: 'jwtToken', refreshKey: 'refreshToken' }, handleAuthRefresh, clearSessionAndLogout);
      } catch (err) {
        logApiError('Error', `Erro ao atualizar permissões localmente após 403: ${(err as any)?.message || err}`, '/permissions', 'GET');
      }
      throw makeApiError('Acesso negado: você não tem permissão para acessar esta funcionalidade.', 403);
    }
    throw await mapErrorResponse(response, endpoint, method);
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
    const etag = response.headers.get('ETag');
    if (etag) {
      setCachedResponse(endpoint, etag, result);
    }
    await cacheGetResult(endpoint, result);
  }

  return result;
}
