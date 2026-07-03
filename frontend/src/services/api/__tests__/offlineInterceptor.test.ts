// Testes do interceptor offline (QA P0 — R17): ciclo de vida do temp-id (CREATE offline gera
// `temp_...`; DELETE offline de temp cancela o CREATE pendente — R17-F3) e branches especiais
// de shopping (batch, /completed) e pantry (/deduct). offlineSync é totalmente mockado.

jest.mock('../../offlineSync', () => ({
  getLocalRecipes: jest.fn(async () => []),
  setLocalRecipes: jest.fn(),
  getLocalPantry: jest.fn(async () => []),
  setLocalPantry: jest.fn(),
  getLocalShopping: jest.fn(async () => []),
  setLocalShopping: jest.fn(),
  addToSyncQueue: jest.fn(),
  removeQueuedActionsByTempId: jest.fn(),
}));

import { handleOfflineMutation, extractId } from '../offlineInterceptor';
import * as offlineSync from '../../offlineSync';

const getLocalRecipes = offlineSync.getLocalRecipes as jest.Mock;
const setLocalRecipes = offlineSync.setLocalRecipes as jest.Mock;
const getLocalPantry = offlineSync.getLocalPantry as jest.Mock;
const setLocalPantry = offlineSync.setLocalPantry as jest.Mock;
const getLocalShopping = offlineSync.getLocalShopping as jest.Mock;
const setLocalShopping = offlineSync.setLocalShopping as jest.Mock;
const addToSyncQueue = offlineSync.addToSyncQueue as jest.Mock;
const removeQueuedActionsByTempId = offlineSync.removeQueuedActionsByTempId as jest.Mock;

describe('offlineInterceptor', () => {
  beforeEach(() => jest.clearAllMocks());

  describe('extractId', () => {
    it('extrai o último segmento do path, ignorando query string', () => {
      expect(extractId('/recipes/abc-123')).toBe('abc-123');
      expect(extractId('/shopping/srv-1?foo=bar')).toBe('srv-1');
    });
  });

  describe('CREATE offline gera item temporário (temp_) no cache e enfileira o CREATE', () => {
    it('POST /recipes: item ganha id temp_, entra no cache e vira CREATE_RECIPE na fila', async () => {
      const result = await handleOfflineMutation('/recipes', 'POST', { title: 'Bolo' });

      expect(result.id).toMatch(/^temp_/);
      expect(result.title).toBe('Bolo');
      expect(setLocalRecipes).toHaveBeenCalledWith([expect.objectContaining({ id: result.id, title: 'Bolo' })]);
      expect(addToSyncQueue).toHaveBeenCalledWith({ type: 'CREATE_RECIPE', data: result });
    });

    it('POST /pantry: item ganha id temp_ e vira CREATE_PANTRY na fila', async () => {
      const result = await handleOfflineMutation('/pantry', 'POST', { name: 'Arroz', quantity: 2 });

      expect(result.id).toMatch(/^temp_/);
      expect(setLocalPantry).toHaveBeenCalledWith([expect.objectContaining({ id: result.id, name: 'Arroz' })]);
      expect(addToSyncQueue).toHaveBeenCalledWith({ type: 'CREATE_PANTRY', data: result });
    });

    it('POST /shopping: item ganha id temp_ e vira CREATE_SHOPPING na fila', async () => {
      const result = await handleOfflineMutation('/shopping', 'POST', { name: 'Leite' });

      expect(result.id).toMatch(/^temp_/);
      expect(setLocalShopping).toHaveBeenCalledWith([expect.objectContaining({ id: result.id, name: 'Leite' })]);
      expect(addToSyncQueue).toHaveBeenCalledWith({ type: 'CREATE_SHOPPING', data: result });
    });
  });

  describe('DELETE offline de item temporário (R17-F3) — cancela o CREATE pendente', () => {
    it('DELETE /shopping/temp_: remove do cache e NÃO enfileira um DELETE órfão', async () => {
      getLocalShopping.mockResolvedValueOnce([{ id: 'temp_abc', name: 'Leite' }]);

      const result = await handleOfflineMutation('/shopping/temp_abc', 'DELETE', undefined);

      expect(result).toBeNull();
      expect(removeQueuedActionsByTempId).toHaveBeenCalledWith('temp_abc');
      expect(addToSyncQueue).not.toHaveBeenCalled();
      expect(setLocalShopping).toHaveBeenCalledWith([]); // removido do cache local
    });

    it('DELETE /recipes/temp_: cancela o CREATE pendente e preserva o resto do cache', async () => {
      getLocalRecipes.mockResolvedValueOnce([{ id: 'temp_r1', title: 'Bolo' }, { id: 'srv-1', title: 'Sopa' }]);

      const result = await handleOfflineMutation('/recipes/temp_r1', 'DELETE', undefined);

      expect(result).toBeNull();
      expect(removeQueuedActionsByTempId).toHaveBeenCalledWith('temp_r1');
      expect(addToSyncQueue).not.toHaveBeenCalled();
      expect(setLocalRecipes).toHaveBeenCalledWith([{ id: 'srv-1', title: 'Sopa' }]);
    });

    it('DELETE /pantry/temp_: cancela o CREATE pendente sem enfileirar DELETE', async () => {
      getLocalPantry.mockResolvedValueOnce([{ id: 'temp_p1', name: 'Arroz' }]);

      const result = await handleOfflineMutation('/pantry/temp_p1', 'DELETE', undefined);

      expect(result).toBeNull();
      expect(removeQueuedActionsByTempId).toHaveBeenCalledWith('temp_p1');
      expect(addToSyncQueue).not.toHaveBeenCalled();
      expect(setLocalPantry).toHaveBeenCalledWith([]);
    });
  });

  describe('DELETE offline de item real (id do servidor) — enfileira o DELETE', () => {
    it('DELETE /shopping/srv-1 enfileira DELETE_SHOPPING', async () => {
      getLocalShopping.mockResolvedValueOnce([{ id: 'srv-1', name: 'Pão' }]);

      const result = await handleOfflineMutation('/shopping/srv-1', 'DELETE', undefined);

      expect(result).toBeNull();
      expect(addToSyncQueue).toHaveBeenCalledWith(expect.objectContaining({ type: 'DELETE_SHOPPING', id: 'srv-1' }));
      expect(removeQueuedActionsByTempId).not.toHaveBeenCalled();
    });

    it('DELETE /recipes/srv-r enfileira DELETE_RECIPE', async () => {
      getLocalRecipes.mockResolvedValueOnce([{ id: 'srv-r', title: 'Sopa' }]);

      await handleOfflineMutation('/recipes/srv-r', 'DELETE', undefined);

      expect(addToSyncQueue).toHaveBeenCalledWith(expect.objectContaining({ type: 'DELETE_RECIPE', id: 'srv-r' }));
      expect(removeQueuedActionsByTempId).not.toHaveBeenCalled();
    });

    it('DELETE /pantry/srv-p enfileira DELETE_PANTRY', async () => {
      getLocalPantry.mockResolvedValueOnce([{ id: 'srv-p', name: 'Arroz' }]);

      await handleOfflineMutation('/pantry/srv-p', 'DELETE', undefined);

      expect(addToSyncQueue).toHaveBeenCalledWith(expect.objectContaining({ type: 'DELETE_PANTRY', id: 'srv-p' }));
      expect(removeQueuedActionsByTempId).not.toHaveBeenCalled();
    });
  });

  describe('branches especiais de shopping', () => {
    it('POST /shopping/batch: cada item ganha temp_ id e vira um CREATE_SHOPPING próprio na fila', async () => {
      getLocalShopping.mockResolvedValueOnce([{ id: 'srv-9', name: 'Café' }]);

      const result = await handleOfflineMutation('/shopping/batch', 'POST', [{ name: 'A' }, { name: 'B' }]);

      expect(result).toBeNull();
      const cacheSalvo = setLocalShopping.mock.calls[0][0];
      expect(cacheSalvo).toHaveLength(3); // item existente + 2 novos
      expect(cacheSalvo[1].id).toMatch(/^temp_/);
      expect(cacheSalvo[2].id).toMatch(/^temp_/);
      expect(addToSyncQueue).toHaveBeenCalledTimes(2);
      expect(addToSyncQueue).toHaveBeenCalledWith({
        type: 'CREATE_SHOPPING',
        data: expect.objectContaining({ name: 'A', id: expect.stringMatching(/^temp_/) }),
      });
      expect(addToSyncQueue).toHaveBeenCalledWith({
        type: 'CREATE_SHOPPING',
        data: expect.objectContaining({ name: 'B', id: expect.stringMatching(/^temp_/) }),
      });
    });

    it('DELETE /shopping/completed: limpa marcados do cache, enfileira só os de id real (temp_ é pulado)', async () => {
      getLocalShopping.mockResolvedValueOnce([
        { id: 'srv-1', name: 'Pão', isChecked: true },
        { id: 'temp_x', name: 'Leite', isChecked: true },
        { id: 'srv-2', name: 'Café', isChecked: false },
      ]);

      const result = await handleOfflineMutation('/shopping/completed', 'DELETE', undefined);

      expect(result).toBeNull();
      expect(setLocalShopping).toHaveBeenCalledWith([{ id: 'srv-2', name: 'Café', isChecked: false }]);
      expect(addToSyncQueue).toHaveBeenCalledTimes(1);
      expect(addToSyncQueue).toHaveBeenCalledWith({ type: 'DELETE_SHOPPING', id: 'srv-1' });
    });
  });

  describe('branch /deduct da dispensa (PATCH)', () => {
    // R17-B2 (fix): o endpoint real é `/pantry/{id}/deduct?quantity=N`; o id do item é o segmento
    // ANTES de "deduct". Antes, extractId devolvia "deduct" e a baixa offline virava no-op silencioso.
    it('endpoint real /pantry/{id}/deduct: deduz o item correto e enfileira UPDATE_PANTRY', async () => {
      getLocalPantry.mockResolvedValueOnce([{ id: 'abc-1', name: 'Arroz', quantity: 5 }]);

      const result = await handleOfflineMutation('/pantry/abc-1/deduct?quantity=2', 'PATCH', undefined);

      expect(result).toBeNull();
      expect(setLocalPantry).toHaveBeenCalledWith([expect.objectContaining({ id: 'abc-1', quantity: 3 })]); // 5 - 2
      expect(addToSyncQueue).toHaveBeenCalledWith({
        type: 'UPDATE_PANTRY',
        id: 'abc-1',
        data: expect.objectContaining({ id: 'abc-1', quantity: 3 }),
      });
    });

    it('deduz com piso em zero quando a quantidade excede o disponível', async () => {
      getLocalPantry.mockResolvedValueOnce([{ id: 'abc-1', name: 'Arroz', quantity: 5 }]);

      const result = await handleOfflineMutation('/pantry/abc-1/deduct?quantity=7', 'PATCH', undefined);

      expect(result).toBeNull();
      expect(setLocalPantry).toHaveBeenCalledWith([expect.objectContaining({ id: 'abc-1', quantity: 0 })]); // 5 - 7 → piso 0
      expect(addToSyncQueue).toHaveBeenCalledWith({
        type: 'UPDATE_PANTRY',
        id: 'abc-1',
        data: expect.objectContaining({ quantity: 0 }),
      });
    });

    it('item inexistente no cache: no-op (sem atualizar cache nem enfileirar)', async () => {
      getLocalPantry.mockResolvedValueOnce([{ id: 'outro', name: 'Feijão', quantity: 9 }]);

      const result = await handleOfflineMutation('/pantry/abc-1/deduct?quantity=2', 'PATCH', undefined);

      expect(result).toBeNull();
      expect(setLocalPantry).not.toHaveBeenCalled();
      expect(addToSyncQueue).not.toHaveBeenCalled();
    });
  });
});
