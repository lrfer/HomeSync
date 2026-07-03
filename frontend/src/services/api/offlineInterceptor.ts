import { getLocalRecipes, setLocalRecipes, getLocalPantry, setLocalPantry, getLocalShopping, setLocalShopping, addToSyncQueue, removeQueuedActionsByTempId } from '../offlineSync';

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

export async function handleOfflineMutation(endpoint: string, method: string, body: any): Promise<any> {
  const cleanMethod = method.toUpperCase();
  let type: string;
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
      if (!(await isTempId(id))) await addToSyncQueue({ type, id });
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
      // O endpoint real é `/pantry/{id}/deduct?quantity=N`: o id do item é o segmento ANTES de "deduct".
      const deductId = extractResourceIdBeforeAction(endpoint);
      const urlParams = new URLSearchParams(endpoint.split('?')[1]);
      const qtyStr = urlParams.get('quantity') || '0';
      const qty = parseFloat(qtyStr);
      const idx = cache.findIndex(p => p.id === deductId);
      if (idx !== -1) {
        cache[idx].quantity = Math.max(0, cache[idx].quantity - qty);
        await setLocalPantry(cache);
        await addToSyncQueue({ type: 'UPDATE_PANTRY', id: deductId, data: cache[idx] });
      }
      return null;
    } else if (cleanMethod === 'DELETE') {
      const filtered = cache.filter(p => p.id !== id);
      await setLocalPantry(filtered);
      if (!(await isTempId(id))) await addToSyncQueue({ type, id });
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
        if (!(await isTempId(id))) await addToSyncQueue({ type, id });
        return null;
      }
    }
  }

  return null;
}

export async function getOfflineFallback<T>(endpoint: string): Promise<T> {
  const cleanPath = endpoint.split('?')[0];
  if (cleanPath.match(/^\/recipes\/.+/)) {
    const id = extractId(cleanPath);
    const cache = await getLocalRecipes();
    const found = cache.find((r: any) => r.id === id) || null;
    return found as T;
  }
  if (cleanPath === '/recipes') {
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
    const end = start + pageSize;
    const items = all.slice(start, end);
    return {
      items,
      currentPage: page,
      pageSize: pageSize,
      totalItems: all.length,
      totalPages: Math.ceil(all.length / pageSize)
    } as any;
  }
  if (cleanPath.startsWith('/recipes/')) {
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
