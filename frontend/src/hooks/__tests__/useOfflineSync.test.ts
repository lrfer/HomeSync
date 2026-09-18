// Gatilhos de drenagem da fila offline. O caso crítico é o (3): quando quem cai é o BACKEND
// (rede sempre de pé), o evento `online` do navegador NUNCA dispara — sem escutar a recuperação
// do backend, a fila ficava parada e itens seguiam presos com id `temp_`.

jest.mock('../../services/offlineSync', () => ({
  setupOnlineListener: jest.fn(() => () => {}),
  syncOfflineData: jest.fn(async () => true),
  getOwnSyncQueue: jest.fn(async () => []),
}));
jest.mock('../../services/api', () => ({
  recipesApi: { create: jest.fn(), update: jest.fn(), delete: jest.fn() },
  pantryApi: { create: jest.fn(), update: jest.fn(), delete: jest.fn() },
  shoppingApi: { create: jest.fn(), update: jest.fn(), delete: jest.fn() },
}));

import { renderHook, act, waitFor } from '@testing-library/react';
import { useOfflineSync } from '../useOfflineSync';
import { syncOfflineData, getOwnSyncQueue } from '../../services/offlineSync';

const syncMock = syncOfflineData as jest.Mock;
const queueMock = getOwnSyncQueue as jest.Mock;

function setOnline(value: boolean) {
  Object.defineProperty(window.navigator, 'onLine', { value, configurable: true });
}

describe('useOfflineSync — drenagem da fila', () => {
  beforeEach(() => {
    jest.clearAllMocks();
    setOnline(true);
    queueMock.mockResolvedValue([]);
  });

  it('não sincroniza na abertura quando a fila está vazia', async () => {
    renderHook(() => useOfflineSync(jest.fn()));

    await waitFor(() => expect(queueMock).toHaveBeenCalled());
    expect(syncMock).not.toHaveBeenCalled();
  });

  it('drena na ABERTURA quando já existe fila pendente de sessão anterior', async () => {
    queueMock.mockResolvedValue([{ dbId: 1, type: 'CREATE_SHOPPING', data: { id: 'temp_x' } }]);

    renderHook(() => useOfflineSync(jest.fn()));

    await waitFor(() => expect(syncMock).toHaveBeenCalledTimes(1));
  });

  it('drena quando o BACKEND volta (evento backend-recovered), sem queda de rede', async () => {
    queueMock.mockResolvedValue([{ dbId: 1, type: 'UPDATE_SHOPPING', id: 'temp_x', data: {} }]);
    renderHook(() => useOfflineSync(jest.fn()));
    await waitFor(() => expect(syncMock).toHaveBeenCalledTimes(1)); // drenagem de abertura

    await act(async () => {
      window.dispatchEvent(new Event('backend-recovered'));
    });

    await waitFor(() => expect(syncMock).toHaveBeenCalledTimes(2));
  });

  it('não tenta sincronizar sem rede, mesmo com backend-recovered', async () => {
    queueMock.mockResolvedValue([{ dbId: 1, type: 'UPDATE_SHOPPING', id: 'temp_x', data: {} }]);
    setOnline(false);
    renderHook(() => useOfflineSync(jest.fn()));

    await act(async () => {
      window.dispatchEvent(new Event('backend-recovered'));
    });

    expect(syncMock).not.toHaveBeenCalled();
  });
});
