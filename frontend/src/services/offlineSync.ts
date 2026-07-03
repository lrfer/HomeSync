import * as dbQueue from './indexedDbQueue';

export type SyncAction = dbQueue.SyncAction;

// === Fila de Sincronização ===

export async function getSyncQueue(): Promise<SyncAction[]> {
  return await dbQueue.getSyncQueue();
}

export async function addToSyncQueue(action: SyncAction): Promise<void> {
  await dbQueue.addToSyncQueue(action);
  // Dispatch event to notify layout badge
  window.dispatchEvent(new Event('offline-queue-changed'));
}

export async function clearSyncQueue(): Promise<void> {
  await dbQueue.clearSyncQueue();
  window.dispatchEvent(new Event('offline-queue-changed'));
}

// Cancela da fila as ações pendentes de um item temporário (id `temp_...`) — usado quando o
// item é criado E deletado ainda offline: em vez de enfileirar um DELETE que o servidor não
// conhece (404 → órfão no sync), removemos o CREATE pendente. (R17-F3)
export async function removeQueuedActionsByTempId(tempId: string): Promise<void> {
  const queue = await dbQueue.getSyncQueue();
  const toRemove = queue.filter(a => a.dbId != null && (a.id === tempId || a.data?.id === tempId));
  for (const action of toRemove) {
    await dbQueue.deleteFromSyncQueue(action.dbId!);
  }
  if (toRemove.length > 0) {
    window.dispatchEvent(new Event('offline-queue-changed'));
  }
}

// === Cache Local de Dados ===

export async function getLocalRecipes(): Promise<any[]> {
  return await dbQueue.getCacheData('recipes');
}

export async function setLocalRecipes(data: any[]): Promise<void> {
  await dbQueue.setCacheData('recipes', data);
}

export async function getLocalPantry(): Promise<any[]> {
  return await dbQueue.getCacheData('pantry');
}

export async function setLocalPantry(data: any[]): Promise<void> {
  await dbQueue.setCacheData('pantry', data);
}

export async function getLocalShopping(): Promise<any[]> {
  return await dbQueue.getCacheData('shopping');
}

export async function setLocalShopping(data: any[]): Promise<void> {
  // Let's create an object store for shopping if not exists or let's use a generic key-value or just add it to database
  // Actually, let's store shopping items in a 'shopping' store. Let's make sure indexedDbQueue handles it
  return await dbQueue.setCacheData('shopping', data);
}

// === Detecção de Conexão e Sincronização Automática ===

export function isOnline(): boolean {
  return navigator.onLine;
}

export interface ApiCallbacks {
  createRecipe: (data: any) => Promise<any>;
  updateRecipe: (id: string, data: any) => Promise<any>;
  deleteRecipe: (id: string) => Promise<any>;
  createPantryItem: (data: any) => Promise<any>;
  updatePantryItem: (id: string, data: any) => Promise<any>;
  deletePantryItem: (id: string) => Promise<any>;
  createShoppingItem?: (data: any) => Promise<any>;
  updateShoppingItem?: (id: string, data: any) => Promise<any>;
  deleteShoppingItem?: (id: string) => Promise<any>;
}

let syncRetryCount = 0;
let lastSyncAttempt = 0;

export async function syncOfflineData(apiCallbacks: ApiCallbacks, force: boolean = false): Promise<boolean> {
  if (!isOnline()) return false;

  if (force) {
    syncRetryCount = 0;
  }

  const now = Date.now();
  if (syncRetryCount > 0) {
    const delay = Math.min(1000 * Math.pow(2, syncRetryCount), 60000); // max 60s
    if (now - lastSyncAttempt < delay) {
      console.warn(`[OfflineSync] Aguardando backoff exponencial (${Math.round((delay - (now - lastSyncAttempt)) / 1000)}s restantes antes de tentar sincronizar novamente)...`);
      return false;
    }
  }

  const queue = await getSyncQueue();
  if (queue.length === 0) {
    syncRetryCount = 0;
    return true;
  }

  lastSyncAttempt = now;
  const failedActions: SyncAction[] = [];

  for (const action of queue) {
    try {
      switch (action.type) {
        case 'CREATE_RECIPE':
          await apiCallbacks.createRecipe(action.data);
          break;
        case 'UPDATE_RECIPE':
          if (action.id) await apiCallbacks.updateRecipe(action.id, action.data);
          break;
        case 'DELETE_RECIPE':
          if (action.id) await apiCallbacks.deleteRecipe(action.id);
          break;
        case 'CREATE_PANTRY':
          await apiCallbacks.createPantryItem(action.data);
          break;
        case 'UPDATE_PANTRY':
          if (action.id) await apiCallbacks.updatePantryItem(action.id, action.data);
          break;
        case 'DELETE_PANTRY':
          if (action.id) await apiCallbacks.deletePantryItem(action.id);
          break;
        case 'CREATE_SHOPPING':
          if (apiCallbacks.createShoppingItem) await apiCallbacks.createShoppingItem(action.data);
          break;
        case 'UPDATE_SHOPPING':
          if (action.id && apiCallbacks.updateShoppingItem) await apiCallbacks.updateShoppingItem(action.id, action.data);
          break;
        case 'DELETE_SHOPPING':
          if (action.id && apiCallbacks.deleteShoppingItem) await apiCallbacks.deleteShoppingItem(action.id);
          break;
        default:
          console.warn('Ação offline desconhecida:', action.type);
      }
      if (action.dbId !== undefined) {
        await dbQueue.deleteFromSyncQueue(action.dbId);
      }
    } catch (error: any) {
      console.error('Falha ao sincronizar ação:', action, error);
      const isPermanentError = error && error.message && 
        (error.message.includes('HTTP 4') || error.message.includes('Acesso negado'));

      if (isPermanentError) {
        console.warn('Erro permanente detectado. Descartando ação offline para evitar bloqueio.', action, error);
        if (action.dbId !== undefined) {
          await dbQueue.deleteFromSyncQueue(action.dbId);
        }
      } else {
        failedActions.push(action);
      }
    }
  }

  if (failedActions.length === 0) {
    syncRetryCount = 0;
  } else {
    syncRetryCount++;
  }

  window.dispatchEvent(new Event('offline-queue-changed'));
  return failedActions.length === 0;
}

// === Listener Global de Conexão ===

// Retorna uma função de cleanup para remover o listener (evita vazamento ao remontar — R17-F2).
export function setupOnlineListener(callback: () => void): () => void {
  window.addEventListener('online', callback);
  return () => window.removeEventListener('online', callback);
}
