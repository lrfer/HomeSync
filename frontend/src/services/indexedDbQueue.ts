export interface SyncAction {
  dbId?: number;
  type: string;
  id?: string;
  data?: any;
  timestamp?: number;
  /**
   * Usuário que originou a alteração.
   *
   * R22-S6: a fila não sabia de quem era. Como `useOfflineSync` drena no boot ANTES do guard de
   * `currentUser`, uma alteração pendente do usuário A era reenviada com o token de B — gravando
   * o dado de um na família do outro. Limpar tudo no logout resolveria o vazamento mas jogaria
   * fora o trabalho offline de A; com o dono marcado, a ação espera A voltar e nunca sobe como B.
   */
  ownerUserId?: string;
}

/** Id do usuário logado no momento, para carimbar/filtrar a fila. */
export function currentOwnerUserId(): string | undefined {
  try {
    const raw = localStorage.getItem('currentUser');
    return raw ? (JSON.parse(raw).id as string | undefined) : undefined;
  } catch {
    return undefined;
  }
}

const DB_NAME = 'homesync_offline_db';
// v2 acrescenta o store de tags: a lista de compras passou a ser agrupada por tag do servidor
// (antes as listas viviam no localStorage), então offline precisa da árvore em cache.
const DB_VERSION = 2;
const QUEUE_STORE = 'sync_queue';
const RECIPES_STORE = 'recipes';
const PANTRY_STORE = 'pantry';
const SHOPPING_STORE = 'shopping';
const TAGS_STORE = 'tags';

function openDB(): Promise<IDBDatabase> {
  return new Promise((resolve, reject) => {
    const request = indexedDB.open(DB_NAME, DB_VERSION);
    request.onerror = () => reject(request.error);
    request.onsuccess = () => resolve(request.result);
    request.onupgradeneeded = () => {
      const db = request.result;
      if (!db.objectStoreNames.contains(QUEUE_STORE)) {
        db.createObjectStore(QUEUE_STORE, { keyPath: 'dbId', autoIncrement: true });
      }
      if (!db.objectStoreNames.contains(RECIPES_STORE)) {
        db.createObjectStore(RECIPES_STORE, { keyPath: 'id' });
      }
      if (!db.objectStoreNames.contains(PANTRY_STORE)) {
        db.createObjectStore(PANTRY_STORE, { keyPath: 'id' });
      }
      if (!db.objectStoreNames.contains(SHOPPING_STORE)) {
        db.createObjectStore(SHOPPING_STORE, { keyPath: 'id' });
      }
      if (!db.objectStoreNames.contains(TAGS_STORE)) {
        db.createObjectStore(TAGS_STORE, { keyPath: 'id' });
      }
    };
  });
}

// Singleton: reutiliza a mesma conexão IDB em vez de abrir uma nova a cada operação.
// Evita leak de conexões sob uso intenso (modo compras com toques rápidos, sync automático).
let _dbInstance: IDBDatabase | null = null;

async function getDb(): Promise<IDBDatabase> {
  if (_dbInstance) {
    // Verifica se a conexão ainda está válida (pode ter sido fechada por versionchange/close)
    try {
      // Tenta criar uma transação simples para validar — se falhar, reabre
      _dbInstance.transaction(QUEUE_STORE, 'readonly');
      return _dbInstance;
    } catch {
      _dbInstance = null;
    }
  }
  _dbInstance = await openDB();
  // Se o navegador fechar a conexão (ex.: upgrade em outra aba), limpa o singleton
  _dbInstance.onclose = () => { _dbInstance = null; };
  _dbInstance.onversionchange = () => { _dbInstance?.close(); _dbInstance = null; };
  return _dbInstance;
}

// === Sync Queue Methods ===

export async function getSyncQueue(): Promise<SyncAction[]> {
  try {
    const db = await getDb();
    return new Promise((resolve, reject) => {
      const transaction = db.transaction(QUEUE_STORE, 'readonly');
      const store = transaction.objectStore(QUEUE_STORE);
      const request = store.getAll();
      request.onerror = () => reject(request.error);
      request.onsuccess = () => resolve(request.result);
    });
  } catch (err) {
    console.error('Failed to get offline queue from IndexedDB', err);
    return [];
  }
}

export async function addToSyncQueue(action: SyncAction): Promise<void> {
  try {
    const db = await getDb();
    return new Promise((resolve, reject) => {
      const transaction = db.transaction(QUEUE_STORE, 'readwrite');
      const store = transaction.objectStore(QUEUE_STORE);
      const request = store.add({
        ...action,
        ownerUserId: action.ownerUserId ?? currentOwnerUserId(),
        timestamp: Date.now()
      });
      request.onerror = () => reject(request.error);
      request.onsuccess = () => resolve();
    });
  } catch (err) {
    console.error('Failed to add to offline queue in IndexedDB', err);
  }
}

// Reescreve uma ação já enfileirada (R20-F1: ao remapear temp_ id → id real do servidor após
// o replay de um CREATE, as ações UPDATE/DELETE pendentes que apontavam para o temp_ precisam
// ser regravadas com o id real, senão viram 404 órfão).
export async function updateSyncAction(action: SyncAction): Promise<void> {
  if (action.dbId == null) return;
  try {
    const db = await getDb();
    return new Promise((resolve, reject) => {
      const transaction = db.transaction(QUEUE_STORE, 'readwrite');
      const store = transaction.objectStore(QUEUE_STORE);
      const request = store.put(action);
      request.onerror = () => reject(request.error);
      request.onsuccess = () => resolve();
    });
  } catch (err) {
    console.error('Failed to update offline queue action in IndexedDB', err);
  }
}

export async function deleteFromSyncQueue(dbId: number): Promise<void> {
  try {
    const db = await getDb();
    return new Promise((resolve, reject) => {
      const transaction = db.transaction(QUEUE_STORE, 'readwrite');
      const store = transaction.objectStore(QUEUE_STORE);
      const request = store.delete(dbId);
      request.onerror = () => reject(request.error);
      request.onsuccess = () => resolve();
    });
  } catch (err) {
    console.error('Failed to delete from offline queue in IndexedDB', err);
  }
}

export async function clearSyncQueue(): Promise<void> {
  try {
    const db = await getDb();
    return new Promise((resolve, reject) => {
      const transaction = db.transaction(QUEUE_STORE, 'readwrite');
      const store = transaction.objectStore(QUEUE_STORE);
      const request = store.clear();
      request.onerror = () => reject(request.error);
      request.onsuccess = () => resolve();
    });
  } catch (err) {
    console.error('Failed to clear offline queue in IndexedDB', err);
  }
}

// === Cache Storage Methods ===

export async function getCacheData(storeName: string): Promise<any[]> {
  try {
    const db = await getDb();
    return new Promise((resolve, reject) => {
      const transaction = db.transaction(storeName, 'readonly');
      const store = transaction.objectStore(storeName);
      const request = store.getAll();
      request.onerror = () => reject(request.error);
      request.onsuccess = () => resolve(request.result);
    });
  } catch (err) {
    console.error(`Failed to get cache data for ${storeName}`, err);
    return [];
  }
}

export async function setCacheData(storeName: string, items: any[]): Promise<void> {
  try {
    const db = await getDb();
    return new Promise<void>((resolve, reject) => {
      const transaction = db.transaction(storeName, 'readwrite');
      const store = transaction.objectStore(storeName);
      
      const clearRequest = store.clear();
      clearRequest.onerror = () => reject(clearRequest.error);
      
      clearRequest.onsuccess = () => {
        let count = 0;
        const itemsArray = Array.isArray(items) ? items : (items ? [items] : []);
        if (itemsArray.length === 0) {
          resolve();
          return;
        }
        for (const item of itemsArray) {
          // Fallback ID if object lacks it
          const id = item.id || item._id || Math.random().toString(36).substring(2);
          const putRequest = store.put({ ...item, id });
          putRequest.onerror = () => reject(putRequest.error);
          putRequest.onsuccess = () => {
            count++;
            if (count === itemsArray.length) {
              resolve();
            }
          };
        }
      };
    });
  } catch (err) {
    console.error(`Failed to set cache data for ${storeName}`, err);
  }
}
