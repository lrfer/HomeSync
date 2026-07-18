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

    // A lista NÃO expõe checkbox: marcar é exclusivo do modo compras (Start Shopping). Antes
    // havia dois mecanismos paralelos de marcar como comprado que não conversavam entre si.
    expect(screen.queryByRole('checkbox')).toBeNull();

    // Entra no modo compras e marca o item lá (toque no card).
    fireEvent.click(screen.getByText(/checklist\.startShopping/));
    fireEvent.click(await screen.findByText('Milk'));

    // Sair com itens marcados pergunta se devem virar comprados.
    fireEvent.click(screen.getByText(/mode\.exit/));
    fireEvent.click(await screen.findByText(/mode\.exitModalYes/));

    // Só então o servidor é chamado — update otimista aplicado ao confirmar.
    await waitFor(() => expect(shoppingApi.update).toHaveBeenCalledTimes(1));
    expect(shoppingApi.update).toHaveBeenCalledWith('item1', expect.objectContaining({ isChecked: true }));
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

    // Marca pelo modo compras (único caminho) e confirma ao sair.
    fireEvent.click(screen.getByText(/checklist\.startShopping/));
    fireEvent.click(await screen.findByText('Milk'));
    fireEvent.click(screen.getByText(/mode\.exit/));
    fireEvent.click(await screen.findByText(/mode\.exitModalYes/));

    // O erro é exibido (app converte alert em snackbar)
    await waitFor(() => expect(screen.getByText(/list\.updateError/)).toBeInTheDocument());

    // Após a falha, o item continua pendente na lista (rollback do update otimista)
    expect(screen.getByText('Milk')).toBeInTheDocument();
  });
});
