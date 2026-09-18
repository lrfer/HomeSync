// Testes do núcleo do offline sync (QA P0 — R17): fila, cancelamento por temp-id (R17-F3),
// backoff/descartes do syncOfflineData e cleanup do listener de reconexão (R17-F2).
// O IndexedDB é substituído por uma fila em memória que imita o autoincrement de `dbId`.

import type { SyncAction } from '../indexedDbQueue';
import type { Recipe, PantryItem, ShoppingItem } from '../../types';

jest.mock('../indexedDbQueue', () => {
  let queue: SyncAction[] = [];
  let nextDbId = 1000;
  let stores: Record<string, any[]> = {};
  return {
    __esModule: true,
    // Helpers exclusivos de teste (não existem no módulo real)
    // Ação sem a chave `ownerUserId` nasce do usuário de teste padrão (como o carimbo real faria);
    // para simular uma ação LEGADA sem dono, passe `ownerUserId: undefined` explicitamente.
    __resetQueue: (items: SyncAction[] = []) => {
      queue = items.map(i => ('ownerUserId' in i ? { ...i } : { ...i, ownerUserId: 'user-test' }));
      nextDbId = 1000;
    },
    __getQueue: () => [...queue],
    __setStore: (name: string, items: any[]) => { stores[name] = items.map(i => ({ ...i })); },
    __getStore: (name: string) => stores[name] ?? [],
    __resetStores: () => { stores = {}; },
    // R22-S6: a fila passou a carimbar o dono da ação para nunca reenviar alteração de um
    // usuário sob o token de outro. O mock espelha o módulo real.
    currentOwnerUserId: jest.fn(() => {
      try {
        const raw = localStorage.getItem('currentUser');
        return raw ? JSON.parse(raw).id : undefined;
      } catch {
        return undefined;
      }
    }),
    getSyncQueue: jest.fn(async () => [...queue]),
    addToSyncQueue: jest.fn(async (action: SyncAction) => {
      const raw = localStorage.getItem('currentUser');
      const owner = raw ? JSON.parse(raw).id : undefined;
      queue.push({ ...action, ownerUserId: action.ownerUserId ?? owner, dbId: nextDbId++, timestamp: Date.now() });
    }),
    updateSyncAction: jest.fn(async (action: SyncAction) => {
      const idx = queue.findIndex(a => a.dbId === action.dbId);
      if (idx !== -1) queue[idx] = { ...action };
    }),
    deleteFromSyncQueue: jest.fn(async (dbId: number) => {
      const idx = queue.findIndex(a => a.dbId === dbId);
      if (idx !== -1) queue.splice(idx, 1);
    }),
    clearSyncQueue: jest.fn(async () => {
      queue = [];
    }),
    getCacheData: jest.fn(async (name: string) => stores[name] ?? []),
    setCacheData: jest.fn(async (name: string, items: any[]) => { stores[name] = items; }),
  };
});

import {
  addToSyncQueue,
  clearSyncQueue,
  getSyncQueue,
  removeQueuedActionsByTempId,
  syncOfflineData,
  setupOnlineListener,
  isOnline,
  setLocalRecipes,
  setLocalPantry,
  setLocalShopping,
  getLocalRecipes,
  getOwnSyncQueue,
  purgeForeignQueueActions,
  clearAllOfflineData,
  ApiCallbacks,
} from '../offlineSync';

const dbMock = jest.requireMock('../indexedDbQueue') as {
  __resetQueue: (items?: SyncAction[]) => void;
  __getQueue: () => SyncAction[];
  __setStore: (name: string, items: any[]) => void;
  __getStore: (name: string) => any[];
  __resetStores: () => void;
  updateSyncAction: jest.Mock;
  getSyncQueue: jest.Mock;
  addToSyncQueue: jest.Mock;
  deleteFromSyncQueue: jest.Mock;
  clearSyncQueue: jest.Mock;
  getCacheData: jest.Mock;
  setCacheData: jest.Mock;
};

// Listener real no window para verificar o evento que atualiza o badge do Layout
const queueChangedListener = jest.fn();

function setNavigatorOnLine(value: boolean) {
  Object.defineProperty(window.navigator, 'onLine', { value, configurable: true });
}

function makeCallbacks(overrides: Partial<ApiCallbacks> = {}): ApiCallbacks {
  return {
    createRecipe: jest.fn().mockResolvedValue({}),
    updateRecipe: jest.fn().mockResolvedValue({}),
    deleteRecipe: jest.fn().mockResolvedValue({}),
    createPantryItem: jest.fn().mockResolvedValue({}),
    updatePantryItem: jest.fn().mockResolvedValue({}),
    deletePantryItem: jest.fn().mockResolvedValue({}),
    createShoppingItem: jest.fn().mockResolvedValue({}),
    updateShoppingItem: jest.fn().mockResolvedValue({}),
    deleteShoppingItem: jest.fn().mockResolvedValue({}),
    ...overrides,
  };
}

describe('offlineSync', () => {
  let consoleErrorSpy: jest.SpyInstance;
  let consoleWarnSpy: jest.SpyInstance;
  let dateNowSpy: jest.SpyInstance | null = null;

  beforeAll(() => {
    window.addEventListener('offline-queue-changed', queueChangedListener);
  });

  afterAll(() => {
    window.removeEventListener('offline-queue-changed', queueChangedListener);
  });

  beforeEach(() => {
    // A fila só sobe ações do usuário logado: estes testes rodam como `user-test`.
    (localStorage.getItem as jest.Mock).mockImplementation((k: string) =>
      k === 'currentUser' ? JSON.stringify({ id: 'user-test' }) : null);
    dbMock.__resetQueue([]);
    dbMock.__resetStores();
    setNavigatorOnLine(true);
    consoleErrorSpy = jest.spyOn(console, 'error').mockImplementation(() => {});
    consoleWarnSpy = jest.spyOn(console, 'warn').mockImplementation(() => {});
  });

  afterEach(() => {
    consoleErrorSpy.mockRestore();
    consoleWarnSpy.mockRestore();
    if (dateNowSpy) {
      dateNowSpy.mockRestore();
      dateNowSpy = null;
    }
  });

  describe('fila de sincronização', () => {
    it('addToSyncQueue persiste a ação e dispara offline-queue-changed', async () => {
      await addToSyncQueue({ type: 'CREATE_RECIPE', data: { id: 'temp_1', title: 'Bolo' } });

      expect(dbMock.addToSyncQueue).toHaveBeenCalledWith(
        expect.objectContaining({ type: 'CREATE_RECIPE', data: { id: 'temp_1', title: 'Bolo' } }),
      );
      expect(await getSyncQueue()).toHaveLength(1);
      expect(queueChangedListener).toHaveBeenCalledTimes(1);
    });

    it('clearSyncQueue esvazia a fila e dispara offline-queue-changed', async () => {
      dbMock.__resetQueue([{ dbId: 1, type: 'CREATE_PANTRY', data: { id: 'temp_2' } }]);

      await clearSyncQueue();

      expect(dbMock.clearSyncQueue).toHaveBeenCalledTimes(1);
      expect(await getSyncQueue()).toHaveLength(0);
      expect(queueChangedListener).toHaveBeenCalledTimes(1);
    });
  });

  describe('removeQueuedActionsByTempId (R17-F3)', () => {
    it('remove ações cujo id OU data.id é o temp id e dispara o evento uma única vez', async () => {
      dbMock.__resetQueue([
        { dbId: 1, type: 'CREATE_SHOPPING', data: { id: 'temp_x', name: 'Leite' } }, // casa por data.id
        { dbId: 2, type: 'UPDATE_SHOPPING', id: 'temp_x', data: { name: 'Leite B' } }, // casa por id
        { dbId: 3, type: 'CREATE_SHOPPING', data: { id: 'temp_outro', name: 'Pão' } }, // não casa
      ]);

      await removeQueuedActionsByTempId('temp_x');

      expect(dbMock.deleteFromSyncQueue).toHaveBeenCalledTimes(2);
      expect(dbMock.deleteFromSyncQueue).toHaveBeenCalledWith(1);
      expect(dbMock.deleteFromSyncQueue).toHaveBeenCalledWith(2);
      const restante = dbMock.__getQueue();
      expect(restante).toHaveLength(1);
      expect(restante[0].dbId).toBe(3);
      expect(queueChangedListener).toHaveBeenCalledTimes(1);
    });

    it('não dispara offline-queue-changed quando nada é removido', async () => {
      dbMock.__resetQueue([{ dbId: 1, type: 'CREATE_SHOPPING', data: { id: 'temp_outro' } }]);

      await removeQueuedActionsByTempId('temp_inexistente');

      expect(dbMock.deleteFromSyncQueue).not.toHaveBeenCalled();
      expect(queueChangedListener).not.toHaveBeenCalled();
    });

    it('ignora ações sem dbId (não tenta deletar chave inexistente no IndexedDB)', async () => {
      dbMock.__resetQueue([{ type: 'CREATE_SHOPPING', data: { id: 'temp_x' } }]); // sem dbId

      await removeQueuedActionsByTempId('temp_x');

      expect(dbMock.deleteFromSyncQueue).not.toHaveBeenCalled();
      expect(queueChangedListener).not.toHaveBeenCalled();
    });
  });

  describe('syncOfflineData', () => {
    beforeEach(async () => {
      // Zera o estado de backoff do módulo (fila vazia + force ⇒ syncRetryCount = 0)
      await syncOfflineData(makeCallbacks(), true);
      queueChangedListener.mockClear();
      dbMock.getSyncQueue.mockClear();
      dbMock.deleteFromSyncQueue.mockClear();
    });

    it('retorna false sem tocar na fila quando está offline', async () => {
      setNavigatorOnLine(false);

      await expect(syncOfflineData(makeCallbacks())).resolves.toBe(false);
      expect(dbMock.getSyncQueue).not.toHaveBeenCalled();
    });

    it('retorna true imediatamente com fila vazia', async () => {
      await expect(syncOfflineData(makeCallbacks())).resolves.toBe(true);
    });

    it('sucesso: despacha cada tipo de ação para o callback certo, limpa a fila e notifica', async () => {
      dbMock.__resetQueue([
        { dbId: 1, type: 'CREATE_RECIPE', data: { title: 'r' } },
        { dbId: 2, type: 'UPDATE_RECIPE', id: 'r1', data: { title: 'r2' } },
        { dbId: 3, type: 'DELETE_RECIPE', id: 'r1' },
        { dbId: 4, type: 'CREATE_PANTRY', data: { name: 'p' } },
        { dbId: 5, type: 'UPDATE_PANTRY', id: 'p1', data: { name: 'p2' } },
        { dbId: 6, type: 'DELETE_PANTRY', id: 'p1' },
        { dbId: 7, type: 'CREATE_SHOPPING', data: { name: 's' } },
        { dbId: 8, type: 'UPDATE_SHOPPING', id: 's1', data: { name: 's2' } },
        { dbId: 9, type: 'DELETE_SHOPPING', id: 's1' },
      ]);
      const cbs = makeCallbacks();

      await expect(syncOfflineData(cbs)).resolves.toBe(true);

      expect(cbs.createRecipe).toHaveBeenCalledWith({ title: 'r' });
      expect(cbs.updateRecipe).toHaveBeenCalledWith('r1', { title: 'r2' });
      expect(cbs.deleteRecipe).toHaveBeenCalledWith('r1');
      expect(cbs.createPantryItem).toHaveBeenCalledWith({ name: 'p' });
      expect(cbs.updatePantryItem).toHaveBeenCalledWith('p1', { name: 'p2' });
      expect(cbs.deletePantryItem).toHaveBeenCalledWith('p1');
      expect(cbs.createShoppingItem).toHaveBeenCalledWith({ name: 's' });
      expect(cbs.updateShoppingItem).toHaveBeenCalledWith('s1', { name: 's2' });
      expect(cbs.deleteShoppingItem).toHaveBeenCalledWith('s1');
      expect(dbMock.__getQueue()).toHaveLength(0);
      expect(queueChangedListener).toHaveBeenCalledTimes(1);
    });

    it('falha transitória mantém a ação na fila e retorna false', async () => {
      dbMock.__resetQueue([{ dbId: 1, type: 'CREATE_RECIPE', data: { title: 'X' } }]);
      const cbs = makeCallbacks({
        createRecipe: jest.fn().mockRejectedValue(new Error('Failed to fetch')),
      });

      await expect(syncOfflineData(cbs)).resolves.toBe(false);

      expect(dbMock.deleteFromSyncQueue).not.toHaveBeenCalled();
      expect(dbMock.__getQueue()).toHaveLength(1);
      expect(queueChangedListener).toHaveBeenCalledTimes(1); // notifica mesmo em falha
    });

    it('backoff exponencial: bloqueia retentativa dentro da janela e volta a tentar depois dela', async () => {
      const t0 = 1_000_000;
      dateNowSpy = jest.spyOn(Date, 'now').mockReturnValue(t0);
      dbMock.__resetQueue([{ dbId: 1, type: 'CREATE_RECIPE', data: { title: 'X' } }]);
      const createRecipe = jest.fn().mockRejectedValue(new Error('Failed to fetch'));
      const cbs = makeCallbacks({ createRecipe });

      // 1ª falha ⇒ syncRetryCount = 1 ⇒ janela de 1000 * 2^1 = 2s
      await expect(syncOfflineData(cbs)).resolves.toBe(false);

      createRecipe.mockClear();
      dateNowSpy.mockReturnValue(t0 + 1_999); // ainda dentro da janela
      await expect(syncOfflineData(cbs)).resolves.toBe(false);
      expect(createRecipe).not.toHaveBeenCalled(); // bloqueado pelo backoff, nem tenta

      dateNowSpy.mockReturnValue(t0 + 2_001); // janela expirada
      createRecipe.mockResolvedValue({});
      await expect(syncOfflineData(cbs)).resolves.toBe(true);
      expect(createRecipe).toHaveBeenCalledTimes(1);
      expect(dbMock.__getQueue()).toHaveLength(0);
    });

    it('force=true ignora o backoff e sincroniza imediatamente', async () => {
      const t0 = 2_000_000;
      dateNowSpy = jest.spyOn(Date, 'now').mockReturnValue(t0);
      dbMock.__resetQueue([{ dbId: 1, type: 'CREATE_PANTRY', data: { name: 'Arroz' } }]);
      const createPantryItem = jest.fn().mockRejectedValueOnce(new Error('Failed to fetch'));
      const cbs = makeCallbacks({ createPantryItem });

      await expect(syncOfflineData(cbs)).resolves.toBe(false); // entra em backoff

      createPantryItem.mockResolvedValue({});
      // Mesmo instante (janela de backoff ativa), mas com force ⇒ tenta assim mesmo
      await expect(syncOfflineData(cbs, true)).resolves.toBe(true);
      expect(dbMock.__getQueue()).toHaveLength(0);
    });

    it('erro permanente (HTTP 4xx) descarta a ação da fila para não travar o sync', async () => {
      dbMock.__resetQueue([{ dbId: 7, type: 'DELETE_PANTRY', id: 'p1' }]);
      const cbs = makeCallbacks({
        deletePantryItem: jest.fn().mockRejectedValue(new Error('HTTP 404: Not Found')),
      });

      // Descartada não conta como falha ⇒ retorna true e zera o backoff
      await expect(syncOfflineData(cbs)).resolves.toBe(true);
      expect(dbMock.deleteFromSyncQueue).toHaveBeenCalledWith(7);
      expect(dbMock.__getQueue()).toHaveLength(0);
    });

    it('erro permanente ("Acesso negado") também descarta a ação', async () => {
      dbMock.__resetQueue([{ dbId: 8, type: 'DELETE_RECIPE', id: 'r1' }]);
      const cbs = makeCallbacks({
        deleteRecipe: jest.fn().mockRejectedValue(new Error('Acesso negado')),
      });

      await expect(syncOfflineData(cbs)).resolves.toBe(true);
      expect(dbMock.__getQueue()).toHaveLength(0);
    });

    it('lote misto: remove as que sincronizaram, mantém só a que falhou transitoriamente', async () => {
      dbMock.__resetQueue([
        { dbId: 1, type: 'CREATE_RECIPE', data: { title: 'ok' } },
        { dbId: 2, type: 'CREATE_PANTRY', data: { name: 'falha' } },
      ]);
      const cbs = makeCallbacks({
        createPantryItem: jest.fn().mockRejectedValue(new Error('Failed to fetch')),
      });

      await expect(syncOfflineData(cbs)).resolves.toBe(false);

      const restante = dbMock.__getQueue();
      expect(restante).toHaveLength(1);
      expect(restante[0].dbId).toBe(2);
    });

    it('ação de tipo desconhecido é removida da fila com aviso (comportamento atual)', async () => {
      dbMock.__resetQueue([{ dbId: 1, type: 'TIPO_INEXISTENTE', data: {} }]);

      await expect(syncOfflineData(makeCallbacks())).resolves.toBe(true);

      expect(consoleWarnSpy).toHaveBeenCalledWith('Ação offline desconhecida:', 'TIPO_INEXISTENTE');
      expect(dbMock.__getQueue()).toHaveLength(0);
    });
  });

  describe('remapeamento de temp_ id após CREATE (R20-F1)', () => {
    // Reset do estado de módulo (backoff/reentrância) — estes blocos são irmãos de `syncOfflineData`.
    beforeEach(async () => { await syncOfflineData(makeCallbacks(), true); });

    it('reescreve o UPDATE pendente e o cache local com o id REAL devolvido pelo servidor', async () => {
      dbMock.__resetQueue([
        { dbId: 1, type: 'CREATE_SHOPPING', data: { id: 'temp_abc', name: 'Leite' } },
        { dbId: 2, type: 'UPDATE_SHOPPING', id: 'temp_abc', data: { id: 'temp_abc', name: 'Leite Desnatado' } },
      ]);
      dbMock.__setStore('shopping', [{ id: 'temp_abc', name: 'Leite' }]);
      const cbs = makeCallbacks({
        // O servidor devolve o item criado com o id REAL.
        createShoppingItem: jest.fn().mockResolvedValue({ id: 'srv-99', name: 'Leite' }),
        updateShoppingItem: jest.fn().mockResolvedValue({}),
      });

      await expect(syncOfflineData(cbs)).resolves.toBe(true);

      // O UPDATE foi enviado para o id REAL (não mais /shopping/temp_abc → 404).
      expect(cbs.updateShoppingItem).toHaveBeenCalledWith('srv-99', expect.objectContaining({ id: 'srv-99' }));
      // A fila esvaziou (nada virou órfão).
      expect(dbMock.__getQueue()).toHaveLength(0);
      // O cache local passou a referenciar o id real.
      expect(dbMock.__getStore('shopping')).toEqual([expect.objectContaining({ id: 'srv-99', name: 'Leite' })]);
    });

    // R24-B1: marcação offline de item criado offline — sobe como PATCH da flag, no id REAL.
    it('CHECK_SHOPPING de item criado offline vai por PATCH no id real, sem PUT do item', async () => {
      dbMock.__resetQueue([
        { dbId: 1, type: 'CREATE_SHOPPING', data: { id: 'temp_abc', name: 'Leite' } },
        { dbId: 2, type: 'CHECK_SHOPPING', id: 'temp_abc', data: { isChecked: true } },
      ]);
      const cbs = makeCallbacks({
        createShoppingItem: jest.fn().mockResolvedValue({ id: 'srv-99', name: 'Leite' }),
        updateShoppingItem: jest.fn(),
        setShoppingItemChecked: jest.fn().mockResolvedValue(undefined),
      });

      await expect(syncOfflineData(cbs)).resolves.toBe(true);

      expect(cbs.setShoppingItemChecked).toHaveBeenCalledWith('srv-99', true);
      expect(cbs.updateShoppingItem).not.toHaveBeenCalled();
      expect(dbMock.__getQueue()).toHaveLength(0);
    });

    it('não remapeia quando o CREATE não tinha temp_ id', async () => {
      dbMock.__resetQueue([{ dbId: 1, type: 'CREATE_PANTRY', data: { name: 'Arroz' } }]);
      const cbs = makeCallbacks({
        createPantryItem: jest.fn().mockResolvedValue({ id: 'srv-1', name: 'Arroz' }),
      });

      await expect(syncOfflineData(cbs)).resolves.toBe(true);
      expect(dbMock.updateSyncAction).not.toHaveBeenCalled();
    });
  });

  describe('classificação de erro por status HTTP (R20-F2)', () => {
    beforeEach(async () => { await syncOfflineData(makeCallbacks(), true); });

    it('erro com status 409 (corpo do servidor mascara a mensagem) é permanente → descarta', async () => {
      // Antes, a mensagem "Base de dados atualizada..." não continha "HTTP 4" → retry eterno.
      const err = Object.assign(new Error('Base de dados atualizada por outro dispositivo. Recarregando dados...'), { status: 409 });
      dbMock.__resetQueue([{ dbId: 1, type: 'UPDATE_SHOPPING', id: 's1', data: {} }]);
      const cbs = makeCallbacks({ updateShoppingItem: jest.fn().mockRejectedValue(err) });

      await expect(syncOfflineData(cbs)).resolves.toBe(true); // descartada não conta como falha
      expect(dbMock.__getQueue()).toHaveLength(0);
    });

    it('erro com status 500 é transitório → mantém na fila', async () => {
      const err = Object.assign(new Error('Erro no servidor'), { status: 500 });
      dbMock.__resetQueue([{ dbId: 1, type: 'UPDATE_SHOPPING', id: 's1', data: {} }]);
      const cbs = makeCallbacks({ updateShoppingItem: jest.fn().mockRejectedValue(err) });

      await expect(syncOfflineData(cbs)).resolves.toBe(false);
      expect(dbMock.__getQueue()).toHaveLength(1);
    });

    it('status 429 (rate limit) é transitório → mantém na fila', async () => {
      const err = Object.assign(new Error('Too many requests'), { status: 429 });
      dbMock.__resetQueue([{ dbId: 1, type: 'UPDATE_SHOPPING', id: 's1', data: {} }]);
      const cbs = makeCallbacks({ updateShoppingItem: jest.fn().mockRejectedValue(err) });

      await expect(syncOfflineData(cbs)).resolves.toBe(false);
      expect(dbMock.__getQueue()).toHaveLength(1);
    });

    it('descarte permanente dispara offline-actions-discarded (R20-F5)', async () => {
      const discardedListener = jest.fn();
      window.addEventListener('offline-actions-discarded', discardedListener);
      const err = Object.assign(new Error('Bad request'), { status: 400 });
      dbMock.__resetQueue([{ dbId: 1, type: 'CREATE_RECIPE', data: { title: 'x' } }]);
      const cbs = makeCallbacks({ createRecipe: jest.fn().mockRejectedValue(err) });

      await syncOfflineData(cbs);

      expect(discardedListener).toHaveBeenCalledTimes(1);
      window.removeEventListener('offline-actions-discarded', discardedListener);
    });
  });

  describe('trava de reentrância (R20-F4)', () => {
    beforeEach(async () => { await syncOfflineData(makeCallbacks(), true); });

    it('segunda chamada concorrente retorna false sem reprocessar a fila', async () => {
      dbMock.__resetQueue([{ dbId: 1, type: 'CREATE_RECIPE', data: { title: 'x' } }]);
      let resolveCreate!: (v: unknown) => void;
      const createRecipe = jest.fn().mockReturnValue(new Promise(res => { resolveCreate = res; }));
      const cbs = makeCallbacks({ createRecipe });

      const p1 = syncOfflineData(cbs);       // entra no lock (create pendente)
      const p2 = syncOfflineData(cbs);       // deve retornar false imediatamente (guard de reentrância)
      await expect(p2).resolves.toBe(false);

      resolveCreate({ id: 'srv-1' });
      await p1;
      expect(createRecipe).toHaveBeenCalledTimes(1); // a 2ª chamada não reprocessou a fila
    });
  });

  describe('setupOnlineListener (R17-F2)', () => {
    it('registra o callback no evento online e o cleanup retornado remove o listener', () => {
      const callback = jest.fn();
      const cleanup = setupOnlineListener(callback);

      window.dispatchEvent(new Event('online'));
      expect(callback).toHaveBeenCalledTimes(1);

      cleanup();
      window.dispatchEvent(new Event('online'));
      expect(callback).toHaveBeenCalledTimes(1); // não dispara de novo após o cleanup
    });
  });

  describe('isOnline', () => {
    it('reflete navigator.onLine', () => {
      setNavigatorOnLine(true);
      expect(isOnline()).toBe(true);
      setNavigatorOnLine(false);
      expect(isOnline()).toBe(false);
    });
  });

  describe('cache local (delegação ao IndexedDB)', () => {
    it('setLocalRecipes/Pantry/Shopping gravam no store correspondente', async () => {
      await setLocalRecipes([{ id: 'r1' } as unknown as Recipe]);
      await setLocalPantry([{ id: 'p1' } as unknown as PantryItem]);
      await setLocalShopping([{ id: 's1' } as unknown as ShoppingItem]);

      expect(dbMock.setCacheData).toHaveBeenCalledWith('recipes', [{ id: 'r1' }]);
      expect(dbMock.setCacheData).toHaveBeenCalledWith('pantry', [{ id: 'p1' }]);
      expect(dbMock.setCacheData).toHaveBeenCalledWith('shopping', [{ id: 's1' }]);
    });

    it('getLocalRecipes lê do store recipes', async () => {
      dbMock.getCacheData.mockResolvedValueOnce([{ id: 'r1' }]);

      await expect(getLocalRecipes()).resolves.toEqual([{ id: 'r1' }]);
      expect(dbMock.getCacheData).toHaveBeenCalledWith('recipes');
    });
  });
});


// R23-F2/F3: a fila é vista sempre pelos olhos de quem está logado.
describe('offlineSync — fila por dono', () => {
  const asUser = (id: string | null) =>
    (localStorage.getItem as jest.Mock).mockImplementation((k: string) =>
      k === 'currentUser' && id ? JSON.stringify({ id }) : null);

  beforeEach(() => {
    dbMock.__resetQueue([
      { dbId: 1, type: 'CREATE_PANTRY', data: { id: 'temp_a' }, ownerUserId: 'user-a' },
      { dbId: 2, type: 'CREATE_PANTRY', data: { id: 'temp_b' }, ownerUserId: 'user-b' },
      { dbId: 3, type: 'CREATE_PANTRY', data: { id: 'temp_legado' }, ownerUserId: undefined },
    ]);
  });

  it('getOwnSyncQueue devolve só as ações do usuário atual — nunca as legadas sem dono', async () => {
    asUser('user-a');
    const own = await getOwnSyncQueue();
    expect(own.map(a => a.dbId)).toEqual([1]);
  });

  it('getOwnSyncQueue sem ninguém logado devolve vazio', async () => {
    asUser(null);
    await expect(getOwnSyncQueue()).resolves.toEqual([]);
  });

  it('purgeForeignQueueActions apaga as de outro dono e as sem dono, preservando as próprias', async () => {
    await purgeForeignQueueActions('user-a');
    expect(dbMock.__getQueue().map(a => a.dbId)).toEqual([1]);
  });

  it('syncOfflineData não reenvia ação de outro usuário', async () => {
    asUser('user-a');
    // Captura o id NA HORA da chamada: o replay remapeia temp_ → id real no mesmo objeto depois.
    const enviados: string[] = [];
    const createPantryItem = jest.fn(async (d: PantryItem) => { enviados.push(d.id!); return { ...d, id: 'real' }; });
    await syncOfflineData({
      createRecipe: jest.fn(), updateRecipe: jest.fn(), deleteRecipe: jest.fn(),
      createPantryItem, updatePantryItem: jest.fn(), deletePantryItem: jest.fn(),
    } as unknown as ApiCallbacks, true);

    expect(enviados).toEqual(['temp_a']);
    // A de user-b e a sem dono ficam e não sobem (a sem dono sai no próximo login).
    expect(dbMock.__getQueue().map(a => a.dbId)).toEqual([2, 3]);
  });

  it('clearAllOfflineData esvazia a fila e os quatro caches', async () => {
    dbMock.__setStore('pantry', [{ id: 'p1' }]);
    await clearAllOfflineData();
    expect(dbMock.__getQueue()).toEqual([]);
    ['recipes', 'pantry', 'shopping', 'tags'].forEach(n => expect(dbMock.__getStore(n)).toEqual([]));
  });
});
