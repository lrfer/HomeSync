import * as dbQueue from './indexedDbQueue';
import { Recipe, PantryItem, ShoppingItem, Tag } from '../types';

export type SyncAction = dbQueue.SyncAction;

// === Fila de Sincronização ===

export async function getSyncQueue(): Promise<SyncAction[]> {
  return await dbQueue.getSyncQueue();
}

/**
 * A fila vista por QUEM ESTÁ LOGADO: só as ações carimbadas com o id dele.
 *
 * Ação SEM dono (gravada antes do carimbo do R22-S6) nunca sobe: não há como saber de quem é, e
 * enviá-la com o token atual gravaria o dado de uma pessoa na família de outra. O login as descarta
 * (`purgeForeignQueueActions`).
 *
 * R23-F3: a drenagem, o sync manual e o contador do header olhavam a fila crua. Com uma ação de
 * outro usuário pendente, a fila "não estava vazia", o sync rodava, não achava nada do usuário
 * atual, devolvia sucesso — e disparava três recargas completas (incluindo todas as receitas) a
 * cada evento de rede. Era a regressão do R20-F7.
 */
export async function getOwnSyncQueue(): Promise<SyncAction[]> {
  const owner = dbQueue.currentOwnerUserId();
  const queue = await dbQueue.getSyncQueue();
  if (!owner) return [];
  return queue.filter(a => a.ownerUserId === owner);
}

/**
 * Descarta as alterações offline pendentes de OUTROS usuários — e as sem dono, que não dá para
 * atribuir a ninguém com segurança.
 *
 * Chamado quando alguém loga. R23-F2: ações de outro dono eram só puladas na drenagem e ficavam
 * no dispositivo para sempre — dado de uma pessoa legível na sessão de outra. Se a sessão do dono
 * expirou e OUTRA pessoa entrou no aparelho, aquela alteração não tem mais para onde ir.
 */
export async function purgeForeignQueueActions(ownerUserId: string): Promise<void> {
  const queue = await dbQueue.getSyncQueue();
  const foreign = queue.filter(a => a.dbId != null && a.ownerUserId !== ownerUserId);
  for (const action of foreign) {
    await dbQueue.deleteFromSyncQueue(action.dbId!);
  }
  if (foreign.length > 0) {
    window.dispatchEvent(new Event('offline-queue-changed'));
  }
}

export async function addToSyncQueue(action: SyncAction): Promise<void> {
  await dbQueue.addToSyncQueue(action);
  // Dispatch event to notify layout badge
  window.dispatchEvent(new Event('offline-queue-changed'));
}

/** Só os caches de leitura (dado da família em repouso); a fila de alterações fica. */
export async function clearOfflineCaches(): Promise<void> {
  await Promise.all([
    dbQueue.setCacheData('recipes', []),
    dbQueue.setCacheData('pantry', []),
    dbQueue.setCacheData('shopping', []),
    dbQueue.setCacheData('tags', [])
  ]);
}

/**
 * Apaga TUDO que o dispositivo guarda da sessão: fila de mutações pendentes e os caches offline
 * (receitas, despensa, compras, tags).
 *
 * R22-S6: o logout limpava só o localStorage e os caches em memória. O IndexedDB ficava intacto,
 * então (a) a despensa/lista/receitas da família anterior seguiam legíveis no aparelho depois de
 * sair, e (b) a fila pendente era drenada no próximo boot COM O TOKEN DO PRÓXIMO USUÁRIO —
 * `useOfflineSync` roda antes do guard de `currentUser` —, escrevendo os dados de um na família
 * do outro. Em app de cozinha compartilhada (tablet da casa) esse é o caminho mais provável de
 * vazamento real.
 */
export async function clearAllOfflineData(): Promise<void> {
  await Promise.all([dbQueue.clearSyncQueue(), clearOfflineCaches()]);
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

export async function getLocalTags(): Promise<Tag[]> {
  return await dbQueue.getCacheData('tags') as Tag[];
}

export async function setLocalTags(data: Tag[]): Promise<void> {
  await dbQueue.setCacheData('tags', data);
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
  setShoppingItemChecked?: (id: string, isChecked: boolean) => Promise<unknown>;
}

let syncRetryCount = 0;
let lastSyncAttempt = 0;
// R20-F4: trava de reentrância — o replay pode ser disparado em duplicata (evento `online` +
// `trigger-manual-sync`), e duas execuções concorrentes leem a MESMA fila e reenviam os mesmos
// CREATEs antes que qualquer uma remova a ação → itens duplicados no servidor.
let syncInProgress = false;

// Erro de rede/HTTP anexa `.status` (core.ts). PERMANENTE = 4xx exceto 408/429 (timeout/rate-limit
// são transitórios). Sem status (falha de rede real): transitório → mantém na fila p/ retry (R20-F2).
function isPermanentError(err: unknown): boolean {
  const status = (err as { status?: number })?.status;
  if (typeof status === 'number') {
    return status >= 400 && status < 500 && status !== 408 && status !== 429;
  }
  // Fallback p/ erros legados sem status anexado.
  const msg = (err as Error)?.message ?? '';
  return msg.includes('HTTP 4') || msg.includes('Acesso negado');
}

// Mapa tipo-de-CREATE → operações de cache local, para remapear o temp_ id após o replay.
function cacheOpsForCreate(type: string): { get: () => Promise<any[]>; set: (d: any[]) => Promise<void> } | null {
  if (type === 'CREATE_RECIPE') return { get: getLocalRecipes, set: setLocalRecipes };
  if (type === 'CREATE_PANTRY') return { get: getLocalPantry, set: setLocalPantry };
  if (type === 'CREATE_SHOPPING') return { get: getLocalShopping, set: setLocalShopping };
  return null;
}

// R20-F1: após um CREATE offline ser reenviado, o servidor devolve o id REAL. Reescreve todas as
// ações pendentes (UPDATE/DELETE) e o item no cache local que ainda referenciam o temp_ id — senão
// a edição/remoção subsequente é enviada para /module/temp_x e o servidor responde 404 (dado perdido).
async function remapTempIdAfterCreate(action: SyncAction, created: unknown, pendingQueue: SyncAction[]): Promise<void> {
  const tempId = action.data?.id as string | undefined;
  const realId = (created as { id?: string })?.id;
  if (!tempId || !tempId.startsWith('temp_') || !realId || realId === tempId) return;

  // 1. Ações ainda na fila (inclui as não visitadas deste mesmo loop — mutação in-place garante
  //    que a iteração seguinte já use o id real).
  for (const a of pendingQueue) {
    let changed = false;
    if (a.id === tempId) { a.id = realId; changed = true; }
    if (a.data && a.data.id === tempId) { a.data.id = realId; changed = true; }
    if (changed && a.dbId != null) await dbQueue.updateSyncAction(a);
  }

  // 2. Cache local: substitui o item temporário pelo id real (mescla campos do servidor).
  const ops = cacheOpsForCreate(action.type);
  if (ops) {
    const cache = await ops.get();
    let changed = false;
    const updated = cache.map(x => {
      if (x.id === tempId) { changed = true; return { ...x, ...(created as object), id: realId }; }
      return x;
    });
    if (changed) await ops.set(updated);
  }
}

export async function syncOfflineData(apiCallbacks: ApiCallbacks, force: boolean = false): Promise<boolean> {
  if (!isOnline()) return false;
  if (syncInProgress) return false; // R20-F4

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

  syncInProgress = true;
  try {
    // R22-S6: só reenvia o que pertence a QUEM ESTÁ LOGADO AGORA. A drenagem roda no boot, antes
    // do guard de `currentUser`, então sem este filtro a alteração pendente do usuário anterior
    // subia com o token do atual — gravando o dado de um na família do outro.
    const queue = await getOwnSyncQueue();

    if (queue.length === 0) {
      syncRetryCount = 0;
      return true;
    }

    lastSyncAttempt = now;
    const failedActions: SyncAction[] = [];
    const discardedActions: SyncAction[] = [];

    for (const action of queue) {
      try {
        switch (action.type) {
          case 'CREATE_RECIPE': {
            const created = await apiCallbacks.createRecipe(action.data);
            await remapTempIdAfterCreate(action, created, queue);
            break;
          }
          case 'UPDATE_RECIPE':
            if (action.id) await apiCallbacks.updateRecipe(action.id, action.data);
            break;
          case 'DELETE_RECIPE':
            if (action.id) await apiCallbacks.deleteRecipe(action.id);
            break;
          case 'CREATE_PANTRY': {
            const created = await apiCallbacks.createPantryItem(action.data);
            await remapTempIdAfterCreate(action, created, queue);
            break;
          }
          case 'UPDATE_PANTRY':
            if (action.id) await apiCallbacks.updatePantryItem(action.id, action.data);
            break;
          case 'DELETE_PANTRY':
            if (action.id) await apiCallbacks.deletePantryItem(action.id);
            break;
          case 'CREATE_SHOPPING': {
            if (apiCallbacks.createShoppingItem) {
              const created = await apiCallbacks.createShoppingItem(action.data);
              await remapTempIdAfterCreate(action, created, queue);
            }
            break;
          }
          case 'UPDATE_SHOPPING':
            if (action.id && apiCallbacks.updateShoppingItem) await apiCallbacks.updateShoppingItem(action.id, action.data);
            break;
          // Marcação feita offline: só a flag, pelo PATCH. Item criado offline chega aqui já com
          // o id real (remapTempIdAfterCreate reescreve `action.id`).
          case 'CHECK_SHOPPING':
            if (action.id && apiCallbacks.setShoppingItemChecked) {
              await apiCallbacks.setShoppingItemChecked(action.id, !!action.data?.isChecked);
            }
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
        console.error('Falha ao sincronizar ação:', action, error);

        if (isPermanentError(error)) {
          console.warn('Erro permanente detectado. Descartando ação offline para evitar bloqueio.', action, error);
          if (action.dbId !== undefined) {
            await dbQueue.deleteFromSyncQueue(action.dbId);
          }
          discardedActions.push(action);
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

    // R20-F5: ações descartadas por erro permanente (a alteração offline do usuário foi perdida)
    // avisam a UI em vez de sumirem só com um console.warn.
    if (discardedActions.length > 0) {
      window.dispatchEvent(new CustomEvent('offline-actions-discarded', { detail: { count: discardedActions.length } }));
    }

    window.dispatchEvent(new Event('offline-queue-changed'));
    return failedActions.length === 0;
  } finally {
    syncInProgress = false;
  }
}

// === Listener Global de Conexão ===

// Retorna uma função de cleanup para remover o listener (evita vazamento ao remontar — R17-F2).
export function setupOnlineListener(callback: () => void): () => void {
  window.addEventListener('online', callback);
  return () => window.removeEventListener('online', callback);
}
