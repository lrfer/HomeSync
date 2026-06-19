import { User, Family, PantryItem, ShoppingItem, Recipe, DietLog, MealPlan } from '../types';
import { isOnline, addToSyncQueue, getLocalRecipes, setLocalRecipes, getLocalPantry, setLocalPantry, getLocalShopping, setLocalShopping } from './offlineSync';
import { sendLog } from './logger';
import { isCapacitor } from '../utils/platform';
import i18n from '../i18n';


export function getApiBase(): string {
  // Para builds Capacitor, defina VITE_API_BASE_URL no .env (ex: http://192.168.1.100:5000/api/v1)
  const envApiBase = import.meta.env.VITE_API_BASE_URL as string | undefined;
  return envApiBase || '/api/v1';
}

/**
 * Wrapper de fetch que lida com JSON automaticamente.
 */
interface CustomRequestInit extends Omit<RequestInit, 'body'> {
  body?: any;
}

function extractId(endpoint: string): string {
  const cleanEndpoint = endpoint.split('?')[0];
  const parts = cleanEndpoint.split('/');
  return parts[parts.length - 1];
}

async function handleOfflineMutation(endpoint: string, method: string, body: any): Promise<any> {
  const cleanMethod = method.toUpperCase();
  let type = '';
  let id = '';

  if (endpoint.startsWith('/recipes')) {
    id = cleanMethod === 'POST' ? '' : extractId(endpoint);
    type = cleanMethod === 'POST' ? 'CREATE_RECIPE' : cleanMethod === 'PUT' ? 'UPDATE_RECIPE' : 'DELETE_RECIPE';
    
    const cache = await getLocalRecipes();
    if (cleanMethod === 'POST') {
      const newId = 'temp_' + Math.random().toString(36).substring(2);
      const newItem = { ...body, id: newId };
      cache.push(newItem);
      await setLocalRecipes(cache);
      await addToSyncQueue({ type, data: newItem });
      return newItem;
    } else if (cleanMethod === 'PUT') {
      const idx = cache.findIndex(r => r.id === id);
      if (idx !== -1) {
        cache[idx] = { ...cache[idx], ...body };
        await setLocalRecipes(cache);
      }
      await addToSyncQueue({ type, id, data: body });
      return body;
    } else if (cleanMethod === 'DELETE') {
      const filtered = cache.filter(r => r.id !== id);
      await setLocalRecipes(filtered);
      await addToSyncQueue({ type, id });
      return null;
    }
  }

  if (endpoint.startsWith('/pantry')) {
    id = cleanMethod === 'POST' ? '' : extractId(endpoint);
    type = cleanMethod === 'POST' ? 'CREATE_PANTRY' : (cleanMethod === 'PUT' || cleanMethod === 'PATCH') ? 'UPDATE_PANTRY' : 'DELETE_PANTRY';
    
    const cache = await getLocalPantry();
    if (cleanMethod === 'POST') {
      const newId = 'temp_' + Math.random().toString(36).substring(2);
      const newItem = { ...body, id: newId };
      cache.push(newItem);
      await setLocalPantry(cache);
      await addToSyncQueue({ type, data: newItem });
      return newItem;
    } else if (cleanMethod === 'PUT') {
      const idx = cache.findIndex(p => p.id === id);
      if (idx !== -1) {
        cache[idx] = { ...cache[idx], ...body };
        await setLocalPantry(cache);
      }
      await addToSyncQueue({ type, id, data: body });
      return body;
    } else if (cleanMethod === 'PATCH' && endpoint.includes('/deduct')) {
      const urlParams = new URLSearchParams(endpoint.split('?')[1]);
      const qtyStr = urlParams.get('quantity') || '0';
      const qty = parseFloat(qtyStr);
      const idx = cache.findIndex(p => p.id === id);
      if (idx !== -1) {
        cache[idx].quantity = Math.max(0, cache[idx].quantity - qty);
        await setLocalPantry(cache);
        await addToSyncQueue({ type: 'UPDATE_PANTRY', id, data: cache[idx] });
      }
      return null;
    } else if (cleanMethod === 'DELETE') {
      const filtered = cache.filter(p => p.id !== id);
      await setLocalPantry(filtered);
      await addToSyncQueue({ type, id });
      return null;
    }
  }

  if (endpoint.startsWith('/shopping')) {
    id = cleanMethod === 'POST' ? '' : extractId(endpoint);
    type = cleanMethod === 'POST' ? 'CREATE_SHOPPING' : cleanMethod === 'PUT' ? 'UPDATE_SHOPPING' : 'DELETE_SHOPPING';

    const cache = await getLocalShopping();
    if (cleanMethod === 'POST') {
      if (endpoint.includes('/batch')) {
        const newItems = (body as any[]).map(x => ({ ...x, id: 'temp_' + Math.random().toString(36).substring(2) }));
        cache.push(...newItems);
        await setLocalShopping(cache);
        for (const item of newItems) {
          await addToSyncQueue({ type: 'CREATE_SHOPPING', data: item });
        }
        return null;
      } else {
        const newId = 'temp_' + Math.random().toString(36).substring(2);
        const newItem = { ...body, id: newId };
        cache.push(newItem);
        await setLocalShopping(cache);
        await addToSyncQueue({ type, data: newItem });
        return newItem;
      }
    } else if (cleanMethod === 'PUT') {
      const idx = cache.findIndex(s => s.id === id);
      if (idx !== -1) {
        cache[idx] = { ...cache[idx], ...body };
        await setLocalShopping(cache);
      }
      await addToSyncQueue({ type, id, data: body });
      return body;
    } else if (cleanMethod === 'DELETE') {
      if (endpoint.includes('/completed')) {
        const filtered = cache.filter(s => !s.isChecked);
        await setLocalShopping(filtered);
        const completed = cache.filter(s => s.isChecked);
        for (const c of completed) {
          if (c.id && !c.id.startsWith('temp_')) {
            await addToSyncQueue({ type: 'DELETE_SHOPPING', id: c.id });
          }
        }
        return null;
      } else {
        const filtered = cache.filter(s => s.id !== id);
        await setLocalShopping(filtered);
        await addToSyncQueue({ type, id });
        return null;
      }
    }
  }

  return null;
}

async function getOfflineFallback<T>(endpoint: string): Promise<T> {
  const cleanPath = endpoint.split('?')[0];
  if (cleanPath.match(/^\/recipes\/.+/)) {
    const id = extractId(cleanPath);
    const cache = await getLocalRecipes();
    const found = cache.find((r: any) => r.id === id) || null;
    return found as T;
  }
  if (cleanPath === '/recipes' || cleanPath.startsWith('/recipes/')) {
    return await getLocalRecipes() as any;
  }
  if (cleanPath.match(/^\/pantry\/.+/)) {
    const id = extractId(cleanPath);
    const cache = await getLocalPantry();
    const found = cache.find((p: any) => p.id === id) || null;
    return found as T;
  }
  if (cleanPath === '/pantry' || cleanPath.startsWith('/pantry/')) {
    return await getLocalPantry() as any;
  }
  if (cleanPath.match(/^\/shopping\/.+/)) {
    const id = extractId(cleanPath);
    const cache = await getLocalShopping();
    const found = cache.find((s: any) => s.id === id) || null;
    return found as T;
  }
  if (cleanPath === '/shopping' || cleanPath.startsWith('/shopping/')) {
    return await getLocalShopping() as any;
  }
  throw new Error("Modo offline: este recurso não possui dados em cache.");
}

function logApiError(level: 'Info' | 'Warning' | 'Error' | 'Fatal', message: string, endpoint: string, method: string): void {
  const source: string = isCapacitor() ? 'Frontend-Mobile' : 'Frontend-Web';
  let userId = '';
  let userEmail = '';
  try {
    const u = localStorage.getItem('currentUser');
    if (u) { const user = JSON.parse(u); userId = user.id || ''; userEmail = user.email || ''; }
  } catch {}
  sendLog({ level, source, message, userId, userEmail, userAgent: navigator.userAgent, requestPath: endpoint, requestMethod: method }).catch(() => {});
}

let _refreshPromise: Promise<string | null> | null = null;

async function tryRefreshToken(): Promise<string | null> {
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

async function request<T = any>(endpoint: string, options: CustomRequestInit = {}): Promise<T> {
  const method = options.method || 'GET';
  const isMutation = method !== 'GET';

  // Interceptar requisições offline imediatamente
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
  // Nota: não enviamos X-User-Id manualmente — o userId é extraído do JWT pelo backend
  // via claim NameIdentifier. O header era redundante e vulnerável a falsificação.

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

    // Se o fetch falhar devido a erro de rede (offline inesperado)
    window.dispatchEvent(new CustomEvent('backend-status-changed', { detail: { available: false } }));
    if (isMutation) {
      return await handleOfflineMutation(endpoint, method, options.body);
    } else {
      try { return await getOfflineFallback(endpoint); } catch { throw fetchErr; }
    }
  }

  // Sincronizar permissões a partir dos cabeçalhos de resposta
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
        const keyParts = errorMsg.split(':'); // just in case it's e.g. "error.recipeNotFound"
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

    // 404 é uma resposta esperada (dado ainda não existe) — não logar como erro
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
    throw new Error(errorMsg);
  }

  // Alimentar o cache offline ao ler dados com sucesso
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

// === Recipes API ===
export const recipesApi = {
  getAll: (): Promise<Recipe[]> =>
    request('/recipes'),
  getById: (id: string): Promise<Recipe> => request(`/recipes/${id}`),
  search: (q: string): Promise<Recipe[]> =>
    request(`/recipes/search?q=${encodeURIComponent(q)}`),
  getByCategory: (category: string): Promise<Recipe[]> =>
    request(`/recipes/category/${encodeURIComponent(category)}`),
  getByTags: (tags: string[]): Promise<Recipe[]> => {
    const params = tags.map(t => `tags=${encodeURIComponent(t)}`).join('&');
    return request(`/recipes/tags?${params}`);
  },
  getAvailable: (exactMatch: boolean = false): Promise<Recipe[]> =>
    request(`/recipes/available?exactMatch=${exactMatch}`),
  create: (recipe: Recipe): Promise<Recipe> => request('/recipes', { method: 'POST', body: recipe }),
  update: (id: string, recipe: Recipe): Promise<void> => request(`/recipes/${id}`, { method: 'PUT', body: recipe }),
  delete: (id: string): Promise<void> => request(`/recipes/${id}`, { method: 'DELETE' }),
  cook: (id: string, servings: number): Promise<any> =>
    request(`/recipes/${id}/cook?servings=${servings}`, { method: 'POST' })
};

// === Pantry API ===
export const pantryApi = {
  getAll: (): Promise<PantryItem[]> =>
    request('/pantry'),
  getById: (id: string): Promise<PantryItem> => request(`/pantry/${id}`),
  getExpiring: (days: number = 3): Promise<PantryItem[]> =>
    request(`/pantry/expiring?days=${days}`),
  create: (item: PantryItem): Promise<PantryItem> => request('/pantry', { method: 'POST', body: item }),
  update: (id: string, item: PantryItem): Promise<void> => request(`/pantry/${id}`, { method: 'PUT', body: item }),
  deduct: (id: string, quantity: number): Promise<void> => request(`/pantry/${id}/deduct?quantity=${quantity}`, { method: 'PATCH' }),
  delete: (id: string): Promise<void> => request(`/pantry/${id}`, { method: 'DELETE' }),
  parseProductOcr: (file: File): Promise<any> => {
    const formData = new FormData();
    formData.append('file', file);
    return request('/pantry/parse-product-ocr', { method: 'POST', body: formData });
  },
  lookupNutrition: (barcode?: string, name?: string): Promise<any> => {
    const params = new URLSearchParams();
    if (barcode) params.append('barcode', barcode);
    if (name) params.append('name', name);
    return request(`/pantry/lookup-nutrition?${params.toString()}`);
  },
  crowdsource: (data: { barcode: string; name: string; brand: string; calories: number; carbs: number; proteins: number; fats: number; fiber: number; sodium: number }): Promise<any> =>
    request('/pantry/crowdsource', { method: 'POST', body: data })
};

// === Diet API ===
export const dietApi = {
  getByDate: (date: string): Promise<DietLog> =>
    request(`/diet/${date}`),
  getByRange: (from: string, to: string): Promise<DietLog[]> =>
    request(`/diet/range?from=${from}&to=${to}`),
  addEntry: (date: string, entry: any): Promise<DietLog> =>
    request(`/diet/${date}/entries`, { method: 'POST', body: entry }),
  upsert: (dietLog: DietLog): Promise<DietLog> => request('/diet', { method: 'PUT', body: dietLog }),
  delete: (id: string): Promise<void> => request(`/diet/${id}`, { method: 'DELETE' }),
  ocrNutrition: (file: File): Promise<{ success: boolean; data: { name: string; unit: string; macros: { calories: number; carbs: number; proteins: number; fats: number } } }> => {
    const formData = new FormData();
    formData.append('file', file);
    return request('/diet/ocr-nutrition', { method: 'POST', body: formData });
  },
};

// === Meal Plan API (rotas unificadas em api/diet/plan/*) ===
export const mealPlanApi = {
  getByWeek: (weekStart: string): Promise<MealPlan> =>
    request(`/diet/plan/${weekStart}`),
  upsert: (plan: MealPlan): Promise<MealPlan> => request('/diet/plan', { method: 'PUT', body: plan }),
  getShoppingList: (weekStart: string): Promise<any[]> =>
    request(`/diet/plan/${weekStart}/shopping-list`),
  generateWeeklyPlan: (weekStart: string): Promise<MealPlan> =>
    request(`/diet/plan/${weekStart}/generate-ai`, { method: 'POST' }),
  delete: (id: string): Promise<void> => request(`/diet/plan/${id}`, { method: 'DELETE' }),
};

// === Shopping API ===
export const shoppingApi = {
  getAll: (): Promise<ShoppingItem[]> =>
    request('/shopping'),
  create: (item: ShoppingItem): Promise<ShoppingItem> => request('/shopping', { method: 'POST', body: item }),
  createBatch: (items: ShoppingItem[]): Promise<void> => request('/shopping/batch', { method: 'POST', body: items }),
  update: (id: string, item: ShoppingItem): Promise<void> => request(`/shopping/${id}`, { method: 'PUT', body: item }),
  delete: (id: string): Promise<void> => request(`/shopping/${id}`, { method: 'DELETE' }),
  getLastPrice: (name: string): Promise<number | null> =>
    request(`/shopping/suggested-price?name=${encodeURIComponent(name)}`),
  getExpenses: (from: string, to: string): Promise<{ totalSpent: number, items: ShoppingItem[] }> =>
    request(`/shopping/expenses?from=${from}&to=${to}`),
  clearCompleted: (): Promise<void> =>
    request('/shopping/completed', { method: 'DELETE' }),
  parseReceiptOcr: (file: File): Promise<any> => {
    const formData = new FormData();
    formData.append('file', file);
    return request('/shopping/parse-receipt-ocr', { method: 'POST', body: formData });
  },
  getFamilyLogs: (familyId: string): Promise<any[]> => request(`/shopping/family-logs?familyId=${familyId}`),
  getSuggestions: (q: string): Promise<{ name: string; unit?: string }[]> => request(`/shopping/suggestions?q=${encodeURIComponent(q)}`),
  getMonthlyExpenses: (months = 6): Promise<{
    label: string;
    year: number;
    month: number;
    totalSpent: number;
    itemCount: number;
  }[]> => request(`/shopping/expenses/monthly?months=${months}`),
  getSmartSuggestions: (limit = 15): Promise<{
    name: string;
    timesBought: number;
    lastBoughtAt: string;
    daysSinceLastBought: number;
    estimatedPrice: number | null;
    unit: string;
  }[]> => request(`/shopping/smart-suggestions?limit=${limit}`),
  finish: (listName: string, checkedIds: string[]): Promise<void> =>
    request('/shopping/finish', { method: 'POST', body: { listName, checkedIds } }),
};

// === Profiles API ===
export const profilesApi = {
  getAll: (): Promise<any[]> => request('/profiles'),
  getById: (id: string): Promise<any> => request(`/profiles/${id}`),
  create: (profile: any): Promise<any> => request('/profiles', { method: 'POST', body: profile }),
  update: (id: string, profile: any): Promise<void> => request(`/profiles/${id}`, { method: 'PUT', body: profile }),
  delete: (id: string): Promise<void> => request(`/profiles/${id}`, { method: 'DELETE' }),
};

// === Auth API ===
export const authApi = {
  login: async (email: string, password?: string | null): Promise<User> => {
    const res = await request<{ user: User, token: string, refreshToken?: string }>('/auth/login', { method: 'POST', body: { email, password } });
    if (!res) {
      throw new Error('Não foi possível conectar ao servidor. Verifique sua conexão de rede ou tente novamente mais tarde.');
    }
    if (res.token) localStorage.setItem('jwtToken', res.token);
    if (res.refreshToken) localStorage.setItem('refreshToken', res.refreshToken);
    return res.user;
  },
  register: async (email: string, password?: string | null, name?: string | null, familyCode?: string | null): Promise<User> => {
    const res = await request<{ user: User, token: string, refreshToken?: string }>('/auth/register', { method: 'POST', body: { email, password, name, familyCode } });
    if (!res) {
      throw new Error('Não foi possível registrar a conta. O servidor não respondeu ou está inacessível.');
    }
    if (res.token) localStorage.setItem('jwtToken', res.token);
    if (res.refreshToken) localStorage.setItem('refreshToken', res.refreshToken);
    return res.user;
  },
  forgotPassword: async (email: string): Promise<{ message: string }> => {
    const res = await request<{ message: string }>('/auth/forgot-password', { method: 'POST', body: { email } });
    if (!res) {
      throw new Error('Não foi possível processar a redefinição de senha. O servidor não respondeu.');
    }
    return res;
  },
  loginBasic: async (email: string, name: string | null, password?: string | null, familyCode?: string | null): Promise<User> => {
    const res = await request<{ user: User, token: string, refreshToken?: string }>('/auth/login-basic', { method: 'POST', body: { email, name, password, familyCode } });
    if (!res) {
      throw new Error('Não foi possível realizar o acesso. O servidor está offline ou inacessível.');
    }
    if (res.token) localStorage.setItem('jwtToken', res.token);
    if (res.refreshToken) localStorage.setItem('refreshToken', res.refreshToken);
    return res.user;
  },
  googleLogin: async (idToken: string, email: string, name: string): Promise<User> => {
    const res = await request<{ user: User, token: string, refreshToken?: string }>('/auth/google-login', { method: 'POST', body: { idToken, email, name } });
    if (!res) {
      throw new Error('Não foi possível realizar o login com o Google. O servidor está offline ou inacessível.');
    }
    if (res.token) localStorage.setItem('jwtToken', res.token);
    if (res.refreshToken) localStorage.setItem('refreshToken', res.refreshToken);
    return res.user;
  },
  createFamily: async (name: string): Promise<Family> => {
    const family = await request<Family>('/auth/create-family', { method: 'POST', body: { name } });
    // Forçar refresh do JWT para que o novo FamilyId seja incluído nas claims
    await tryRefreshToken();
    return family;
  },
  joinFamily: async (familyCode: string): Promise<User> => {
    const user = await request<User>('/auth/join-family', { method: 'POST', body: { familyCode } });
    // Forçar refresh do JWT para que o novo FamilyId seja incluído nas claims
    await tryRefreshToken();
    return user;
  },
  getFamilyMembers: (familyId: string): Promise<User[]> => request(`/auth/family-members/${familyId}`),
  updateMemberRole: (id: string, role: string, allowedTabs: string[]): Promise<void> => request(`/auth/update-member-role/${id}`, { method: 'PUT', body: { role, allowedTabs } }),
  getAllUsers: (): Promise<User[]> => request(`/auth/users`),
  getFamily: (familyId: string): Promise<Family> => request(`/auth/family/${familyId}`),
  getUser: (id: string): Promise<User> => request(`/auth/user/${id}`),
  removeFromFamily: (id: string): Promise<void> => request(`/auth/remove-from-family/${id}`, { method: 'PUT' }),
  changePassword: (currentPassword: string, newPassword: string): Promise<{ success: boolean, message: string }> => request('/auth/change-password', { method: 'PUT', body: { currentPassword, newPassword } }),
  deleteAccount: (password: string): Promise<void> => request('/auth/delete-account', { method: 'DELETE', body: { password } }),
  exportData: async (): Promise<void> => {
    const data = await request('/auth/export-data');
    const blob = new Blob([JSON.stringify(data, null, 2)], { type: 'application/json' });
    const url = window.URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = `homesync-user-data-${new Date().toISOString().split('T')[0]}.json`;
    document.body.appendChild(a);
    a.click();
    document.body.removeChild(a);
    window.URL.revokeObjectURL(url);
  },
  leaveFamily: (): Promise<User> => request('/auth/leave-family', { method: 'PUT' })
};
