import * as dbQueue from './indexedDbQueue';
import { Recipe, PantryItem, ShoppingItem } from '../types';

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

export async function getLocalRecipes(): Promise<Recipe[]> {
  return await dbQueue.getCacheData('recipes') as Recipe[];
}

export async function setLocalRecipes(data: Recipe[]): Promise<void> {
  await dbQueue.setCacheData('recipes', data);
}

export async function getLocalPantry(): Promise<PantryItem[]> {
  return await dbQueue.getCacheData('pantry') as PantryItem[];
}

export async function setLocalPantry(data: PantryItem[]): Promise<void> {
  await dbQueue.setCacheData('pantry', data);
}

export async function getLocalShopping(): Promise<ShoppingItem[]> {
  return await dbQueue.getCacheData('shopping') as ShoppingItem[];
}

export async function setLocalShopping(data: ShoppingItem[]): Promise<void> {
  // Let's create an object store for shopping if not exists or let's use a generic key-value or just add it to database
  // Actually, let's store shopping items in a 'shopping' store. Let's make sure indexedDbQueue handles it
  return await dbQueue.setCacheData('shopping', data);
}

// === Detecção de Conexão e Sincronização Automática ===

export function isOnline(): boolean {
  return navigator.onLine;
}

export interface ApiCallbacks {
  createRecipe: (data: Recipe) => Promise<unknown>;
  updateRecipe: (id: string, data: Recipe) => Promise<unknown>;
  deleteRecipe: (id: string) => Promise<unknown>;
  createPantryItem: (data: PantryItem) => Promise<unknown>;
  updatePantryItem: (id: string, data: PantryItem) => Promise<unknown>;
  deletePantryItem: (id: string) => Promise<unknown>;
  createShoppingItem?: (data: ShoppingItem) => Promise<unknown>;
  updateShoppingItem?: (id: string, data: ShoppingItem) => Promise<unknown>;
  deleteShoppingItem?: (id: string) => Promise<unknown>;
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
    } catch (error) {
      const err = error as Error;
      console.error('Falha ao sincronizar ação:', action, err);
      const isPermanentError = err && err.message && 
        (err.message.includes('HTTP 4') || err.message.includes('Acesso negado'));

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
