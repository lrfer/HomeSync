import { getLocalRecipes, setLocalRecipes, getLocalPantry, setLocalPantry, getLocalShopping, setLocalShopping, getLocalTags, addToSyncQueue, removeQueuedActionsByTempId } from '../offlineSync';
import i18n from '../../i18n';

// DELETE offline de um item temporário (nunca sincronizado): remove do cache e cancela o CREATE
// pendente, em vez de enfileirar um DELETE que o servidor não conhece (evita órfão no sync — R17-F3).
async function isTempId(id: string): Promise<boolean> {
  if (!id.startsWith('temp_')) return false;
  await removeQueuedActionsByTempId(id);
  return true;
}

export function extractId(endpoint: string): string {
  const cleanEndpoint = endpoint.split('?')[0];
  const parts = cleanEndpoint.split('/');
  return parts[parts.length - 1];
}

// Para endpoints de ação com sufixo (ex.: `/pantry/{id}/deduct`), o id do recurso é o
// penúltimo segmento — extractId devolveria o sufixo ("deduct") em vez do id (R17-B2/deduct).
export function extractResourceIdBeforeAction(endpoint: string): string {
  const cleanEndpoint = endpoint.split('?')[0];
  const parts = cleanEndpoint.split('/').filter(Boolean);
  return parts.length >= 2 ? parts[parts.length - 2] : '';
}

// R19-A1: mutação sem representação offline (finish, OCR, cook, crowdsource, diet, mealplan...)
// deve FALHAR com mensagem clara. Antes, qualquer POST em /shopping|/pantry|/recipes caía no
// branch genérico de CREATE e fabricava item-lixo `temp_` no cache e na fila de sync (ex.: o
// abort do OCR por timeout virava um CREATE_SHOPPING vazio), e módulos não mapeados (/diet)
// retornavam null — a mutação era perdida em silêncio.
function offlineActionUnavailable(): never {
  throw new Error(i18n.t('error.offlineActionUnavailable', {
    ns: 'common',
    defaultValue: 'Esta ação não está disponível no modo offline. Conecte-se e tente novamente.',
  }));
}

function tempId(): string {
  return 'temp_' + Math.random().toString(36).substring(2);
}

type CacheOps = {
  get: () => Promise<any[]>;
  set: (items: any[]) => Promise<void> | void;
  createType: string;
  updateType: string;
  deleteType: string;
};

const recipeOps: CacheOps = {
  get: getLocalRecipes, set: setLocalRecipes,
  createType: 'CREATE_RECIPE', updateType: 'UPDATE_RECIPE', deleteType: 'DELETE_RECIPE',
};
const pantryOps: CacheOps = {
  get: getLocalPantry, set: setLocalPantry,
  createType: 'CREATE_PANTRY', updateType: 'UPDATE_PANTRY', deleteType: 'DELETE_PANTRY',
};
const shoppingOps: CacheOps = {
  get: getLocalShopping, set: setLocalShopping,
  createType: 'CREATE_SHOPPING', updateType: 'UPDATE_SHOPPING', deleteType: 'DELETE_SHOPPING',
};

async function offlineCreate(ops: CacheOps, body: any): Promise<any> {
  const cache = await ops.get();
  const newItem = { ...body, id: tempId() };
  cache.push(newItem);
  await ops.set(cache);
  await addToSyncQueue({ type: ops.createType, data: newItem });
  return newItem;
}

async function offlineUpdate(ops: CacheOps, id: string, body: any): Promise<any> {
  const cache = await ops.get();
  const idx = cache.findIndex(x => x.id === id);
  if (idx !== -1) {
    cache[idx] = { ...cache[idx], ...body };
    await ops.set(cache);
  }
  await addToSyncQueue({ type: ops.updateType, id, data: body });
  return body;
}

async function offlineDelete(ops: CacheOps, id: string): Promise<null> {
  const cache = await ops.get();
  await ops.set(cache.filter(x => x.id !== id));
  if (!(await isTempId(id))) await addToSyncQueue({ type: ops.deleteType, id });
  return null;
}

export async function handleOfflineMutation(endpoint: string, method: string, body: any): Promise<any> {
  const cleanMethod = method.toUpperCase();
  const segments = endpoint.split('?')[0].split('/').filter(Boolean);
  const [module, second, third] = segments;

  // Roteamento EXPLÍCITO por rota suportada (R19-A1): só CRUD com semântica offline conhecida.
  if (module === 'recipes') {
    if (cleanMethod === 'POST' && segments.length === 1) return offlineCreate(recipeOps, body);
    if (cleanMethod === 'PUT' && segments.length === 2) return offlineUpdate(recipeOps, second, body);
    if (cleanMethod === 'DELETE' && segments.length === 2) return offlineDelete(recipeOps, second);
    return offlineActionUnavailable(); // /recipes/{id}/cook etc.
  }

  if (module === 'pantry') {
    if (cleanMethod === 'POST' && segments.length === 1) return offlineCreate(pantryOps, body);
    if ((cleanMethod === 'PUT' || cleanMethod === 'PATCH') && segments.length === 2) {
      return offlineUpdate(pantryOps, second, body);
    }
    if (cleanMethod === 'PATCH' && segments.length === 3 && third === 'deduct') {
      // O endpoint real é `/pantry/{id}/deduct?quantity=N`: o id do item é o segmento ANTES de "deduct".
      const urlParams = new URLSearchParams(endpoint.split('?')[1]);
      const qty = parseFloat(urlParams.get('quantity') || '0');
      const cache = await getLocalPantry();
      const idx = cache.findIndex(p => p.id === second);
      if (idx !== -1) {
        cache[idx].quantity = Math.max(0, cache[idx].quantity - qty);
        await setLocalPantry(cache);
        await addToSyncQueue({ type: 'UPDATE_PANTRY', id: second, data: cache[idx] });
      }
      return null;
    }
    if (cleanMethod === 'DELETE' && segments.length === 2) return offlineDelete(pantryOps, second);
    return offlineActionUnavailable(); // parse-product-ocr, crowdsource etc.
  }

  if (module === 'shopping') {
    if (cleanMethod === 'POST' && segments.length === 1) return offlineCreate(shoppingOps, body);
    if (cleanMethod === 'POST' && segments.length === 2 && second === 'batch') {
      const cache = await getLocalShopping();
      const newItems = (body as any[]).map(x => ({ ...x, id: tempId() }));
      cache.push(...newItems);
      await setLocalShopping(cache);
      for (const item of newItems) {
        await addToSyncQueue({ type: 'CREATE_SHOPPING', data: item });
      }
      return null;
    }
    if (cleanMethod === 'PUT' && segments.length === 2) return offlineUpdate(shoppingOps, second, body);
    // `/shopping/{id}/check` (PATCH só da flag): aplica no cache e enfileira SÓ a flag, como
    // CHECK_SHOPPING, reenviada pelo mesmo PATCH. R24-B1: antes ia o item COMPLETO por PUT, que
    // sobrescrevia preço/categoria editados por outro comprador enquanto este estava offline.
    if (cleanMethod === 'PATCH' && segments.length === 3 && third === 'check') {
      const cache = await getLocalShopping();
      const idx = cache.findIndex(s => s.id === second);
      const isChecked = !!(body as { isChecked?: boolean } | undefined)?.isChecked;
      if (idx !== -1) {
        cache[idx] = { ...cache[idx], isChecked, checkedAt: isChecked ? new Date().toISOString() : null };
        await setLocalShopping(cache);
        await addToSyncQueue({ type: 'CHECK_SHOPPING', id: second, data: { isChecked } });
      }
      return null;
    }
    if (cleanMethod === 'DELETE' && segments.length === 2 && second === 'completed') {
      const cache = await getLocalShopping();
      await setLocalShopping(cache.filter(s => !s.isChecked));
      for (const c of cache.filter(s => s.isChecked)) {
        if (c.id && !c.id.startsWith('temp_')) {
          await addToSyncQueue({ type: 'DELETE_SHOPPING', id: c.id });
        }
      }
      return null;
    }
    if (cleanMethod === 'DELETE' && segments.length === 2) return offlineDelete(shoppingOps, second);
    return offlineActionUnavailable(); // finish, parse-receipt-ocr etc.
  }

  // Módulos sem suporte offline (/diet, /mealplan, /auth...): falha explícita em vez de
  // retornar null e perder a mutação em silêncio (R19-A1).
  return offlineActionUnavailable();
}

// Segmentos de /recipes|/pantry|/shopping que são AÇÕES de leitura, não ids de recurso —
// nunca devem cair no lookup por id (R19-A1: `/shopping/suggestions` devolvia `null` a quem
// esperava array, poluindo caches de UI).
const READ_ACTION_SEGMENTS = new Set([
  'search', 'category', 'tags', 'available',            // recipes
  'expiring', 'lookup-nutrition',                       // pantry
  'suggestions', 'smart-suggestions', 'suggested-price',
  'expenses', 'purchases', 'family', 'completed', 'batch', // shopping
]);

export async function getOfflineFallback<T>(endpoint: string): Promise<T> {
  const cleanPath = endpoint.split('?')[0];
  const segments = cleanPath.split('/').filter(Boolean);
  const [module, second] = segments;
  const isIdLookup = segments.length === 2 && !READ_ACTION_SEGMENTS.has(second);

  if (module === 'recipes') {
    if (isIdLookup) {
      const cache = await getLocalRecipes();
      return (cache.find((r: any) => r.id === second) || null) as T;
    }
    if (segments.length === 1) {
      const all = await getLocalRecipes();
      const queryStr = endpoint.includes('?') ? endpoint.split('?')[1] : '';
      const params = new URLSearchParams(queryStr);
      const pageStr = params.get('page');
      const pageSizeStr = params.get('pageSize');

      if (!pageStr && !pageSizeStr) {
        return {
          items: all,
          currentPage: 1,
          pageSize: all.length,
          totalItems: all.length,
          totalPages: 1
        } as any;
      }

      const page = parseInt(pageStr || '1', 10);
      const pageSize = parseInt(pageSizeStr || '12', 10);
      const start = (page - 1) * pageSize;
      const items = all.slice(start, start + pageSize);
      return {
        items,
        currentPage: page,
        pageSize: pageSize,
        totalItems: all.length,
        totalPages: Math.ceil(all.length / pageSize)
      } as any;
    }
  }

  if (module === 'pantry') {
    if (isIdLookup) {
      const cache = await getLocalPantry();
      return (cache.find((p: any) => p.id === second) || null) as T;
    }
    if (segments.length === 1) {
      return await getLocalPantry() as any;
    }
    // `/pantry/expiring?days=N` tem representação fiel offline: filtra o cache local
    // pela data de validade (Dashboard/notificações iteram o resultado — null quebrava).
    if (segments.length === 2 && second === 'expiring') {
      const params = new URLSearchParams(endpoint.split('?')[1] || '');
      const days = parseInt(params.get('days') || '3', 10);
      const cutoff = Date.now() + days * 24 * 60 * 60 * 1000;
      const all = await getLocalPantry();
      return all.filter((p: any) =>
        p.expirationDate && new Date(p.expirationDate).getTime() <= cutoff
      ) as any;
    }
  }

  if (module === 'shopping') {
    if (isIdLookup) {
      const cache = await getLocalShopping();
      return (cache.find((s: any) => s.id === second) || null) as T;
    }
    if (segments.length === 1) {
      return await getLocalShopping() as any;
    }
  }

  // A lista de compras agora é agrupada pela árvore de tags do servidor; sem este cache a tela
  // inteira quebraria offline (antes as "listas" viviam no localStorage do próprio dispositivo).
  if (module === 'tags' && segments.length === 1) {
    return await getLocalTags() as any;
  }

  // Ações de leitura sem cache fiel (suggestions, expenses, search...): erro explícito —
  // os callers já tratam falha; devolver null/lista errada seria pior (R19-A1).
  throw new Error("Modo offline: este recurso não possui dados em cache.");
}
