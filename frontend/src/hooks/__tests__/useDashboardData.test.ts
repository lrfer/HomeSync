import { renderHook, waitFor, act } from '@testing-library/react';
import { useDashboardData } from '../useDashboardData';
import { shoppingApi, pantryApi } from '../../services/api';

jest.mock('../../services/api', () => ({
  shoppingApi: {
    getExpenses: jest.fn(),
    getAll: jest.fn(),
    getMonthlyExpenses: jest.fn(),
  },
  pantryApi: {
    getAll: jest.fn(),
    getExpiring: jest.fn(),
  },
}));

describe('useDashboardData — guarda de corrida (R22-P1)', () => {
  beforeEach(() => {
    jest.clearAllMocks();
    (pantryApi.getAll as jest.Mock).mockResolvedValue([]);
    (pantryApi.getExpiring as jest.Mock).mockResolvedValue([]);
    (shoppingApi.getAll as jest.Mock).mockResolvedValue([]);
    (shoppingApi.getMonthlyExpenses as jest.Mock).mockResolvedValue([]);
  });

  it('não sobrescreve com dados stale quando a carga do perfil anterior resolve tarde', async () => {
    // getExpenses fica pendente; controlamos a ordem de resolução manualmente.
    const resolvers: Array<(v: unknown) => void> = [];
    (shoppingApi.getExpenses as jest.Mock).mockImplementation(
      () => new Promise((res) => resolvers.push(res))
    );

    const { result, rerender } = renderHook(({ pid }) => useDashboardData(pid), {
      initialProps: { pid: 'A' },
    });

    // Carga do perfil A em andamento (getExpenses pendente)
    await waitFor(() => expect(resolvers.length).toBe(1));

    // Troca para o perfil B — deve cancelar a carga de A
    rerender({ pid: 'B' });
    await waitFor(() => expect(resolvers.length).toBe(2));

    // B resolve primeiro (200)
    await act(async () => {
      resolvers[1]({ totalSpent: 200, items: [] });
    });
    await waitFor(() => expect(result.current.totalSpent).toBe(200));

    // A (cancelada) resolve depois com 100 — NÃO pode sobrescrever B
    await act(async () => {
      resolvers[0]({ totalSpent: 100, items: [] });
      await Promise.resolve();
    });

    expect(result.current.totalSpent).toBe(200);
  });
});
