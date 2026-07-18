import { render, screen, fireEvent, waitFor } from '@testing-library/react';
import ShoppingListPage from '../ShoppingListPage';
import { SnackbarProvider } from '../../context/SnackbarContext';
import { shoppingApi } from '../../services/api/shoppingApi';

jest.mock('../../services/api/shoppingApi', () => ({
  shoppingApi: {
    getAll: jest.fn(),
    create: jest.fn(),
    update: jest.fn(),
    delete: jest.fn(),
    clearPurchased: jest.fn(),
    getSuggestions: jest.fn(() => Promise.resolve([])),
  }
}));

jest.mock('react-i18next', () => ({
  useTranslation: () => ({
    t: (key: string) => key,
  }),
}));

jest.mock('../../context/AuthContext', () => ({
  useAuth: () => ({
    user: { id: 'u1', role: 'User', allowedTabs: ['Shopping'] },
    token: 'mock-token',
    loading: false,
  })
}));

jest.mock('../../i18n', () => ({
  t: (k: string) => k
}));

jest.mock('../../services/indexedDbQueue', () => ({
  openDB: jest.fn(),
  getQueue: jest.fn(),
  addToQueue: jest.fn(),
  removeFromQueue: jest.fn(),
  getCacheData: jest.fn(),
  setCacheData: jest.fn(),
}));

jest.mock('../../services/offlineSync', () => ({
  isOnline: jest.fn(() => true),
  setLocalShopping: jest.fn(),
  getLocalShopping: jest.fn(),
}));

jest.mock('../../services/widgetSync', () => ({
  syncShoppingWidgetData: jest.fn(() => Promise.resolve()),
}));

jest.mock('../../services/signalr', () => ({
  sendPresenceNotification: jest.fn(() => Promise.resolve()),
}));



describe('ShoppingListPage', () => {
  beforeEach(() => {
    jest.clearAllMocks();
  });

  it('aplica update otimista ao marcar item, sem recarregar a lista (R2-F1)', async () => {
    const mockItem = {
      id: 'item1',
      name: 'Milk',
      quantity: 1,
      unit: 'un',
      isChecked: false,
      profileId: 'prof1'
    };

    (shoppingApi.getAll as jest.Mock).mockResolvedValue([mockItem]);
    (shoppingApi.update as jest.Mock).mockResolvedValue({ ...mockItem, isChecked: true });

    render(
        <SnackbarProvider>
          <ShoppingListPage profileId="prof1" />
        </SnackbarProvider>
    );

    // Carga inicial: getAll chamado uma vez na montagem
    await waitFor(() => expect(screen.getByText('Milk')).toBeInTheDocument());
    expect(shoppingApi.getAll).toHaveBeenCalledTimes(1);

    const checkbox = screen.getByRole('checkbox') as HTMLInputElement;
    expect(checkbox.checked).toBe(false);

    // Marca o item — update otimista
    fireEvent.click(checkbox);

    // O item PERMANECE na lista, apenas marcado. Antes ele sumia (a lista só renderizava os
    // pendentes), o que confundia: é uma lista de compras, marcar não deve esconder o item.
    await waitFor(() => expect((screen.getByRole('checkbox') as HTMLInputElement).checked).toBe(true));
    expect(screen.getByText('Milk')).toBeInTheDocument();

    expect(shoppingApi.update).toHaveBeenCalledTimes(1);
    expect(shoppingApi.update).toHaveBeenCalledWith('item1', expect.objectContaining({ isChecked: true }));

    // R2-F1: o sucesso do toggle NÃO dispara reload redundante (getAll segue em 1)
    await Promise.resolve();
    expect(shoppingApi.getAll).toHaveBeenCalledTimes(1);
  });

  it('faz rollback do item ao falhar o update (R2-F1)', async () => {
    const mockItem = {
      id: 'item1',
      name: 'Milk',
      quantity: 1,
      unit: 'un',
      isChecked: false,
      profileId: 'prof1'
    };

    (shoppingApi.getAll as jest.Mock).mockResolvedValue([mockItem]);
    (shoppingApi.update as jest.Mock).mockRejectedValue(new Error('boom'));

    render(
        <SnackbarProvider>
          <ShoppingListPage profileId="prof1" />
        </SnackbarProvider>
    );

    await waitFor(() => expect(screen.getByText('Milk')).toBeInTheDocument());

    const checkbox = screen.getByRole('checkbox') as HTMLInputElement;
    fireEvent.click(checkbox);

    // O erro é exibido (app converte alert em snackbar)
    await waitFor(() => expect(screen.getByText(/list\.updateError/)).toBeInTheDocument());

    // Após a falha, o item volta para a lista de pendentes (rollback) e desmarcado
    expect(screen.getByText('Milk')).toBeInTheDocument();
    expect((screen.getByRole('checkbox') as HTMLInputElement).checked).toBe(false);
  });
});
