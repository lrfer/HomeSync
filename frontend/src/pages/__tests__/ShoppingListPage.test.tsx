import { render, screen, fireEvent, waitFor } from '@testing-library/react';
import ShoppingListPage from '../ShoppingListPage';
import { SnackbarProvider } from '../../context/SnackbarContext';
import { shoppingApi } from '../../services/api/shoppingApi';

jest.mock('../../services/api/shoppingApi', () => ({
  shoppingApi: {
    getAll: jest.fn(),
    create: jest.fn(),
    update: jest.fn(),
    setChecked: jest.fn(),
    delete: jest.fn(),
    finish: jest.fn(() => Promise.resolve()),
    clearPurchased: jest.fn(),
    getSuggestions: jest.fn(() => Promise.resolve([])),
  }
}));

jest.mock('../../services/api/tagsApi', () => ({
  tagsApi: {
    // Perfil sem configuração: só a "Geral", sem subtags → entra direto, sem seletor de escopo.
    getTree: jest.fn(() => Promise.resolve([
      { id: 'tag-geral', name: 'Geral', parentId: null, scope: 'shopping', usageFrequency: 0, itemCount: 1, children: [] },
    ])),
    create: jest.fn(),
    rename: jest.fn(),
    delete: jest.fn(),
  }
}));

jest.mock('react-i18next', () => ({
  useTranslation: () => ({
    t: (key: string) => key,
  }),
  // O modal de finalizar usa <Trans>; ecoa a chave, como o `t` acima.
  Trans: ({ i18nKey }: { i18nKey: string }) => i18nKey,
}));

jest.mock('../../context/AuthContext', () => ({
  useAuth: () => ({
    currentUser: { id: 'u1', name: 'Ana', email: 'ana@test.com', role: 'Member', allowedTabs: ['shopping'] },
    activeProfile: 'prof1',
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
  setLocalTags: jest.fn(),
  getLocalTags: jest.fn(() => Promise.resolve([])),
}));

jest.mock('../../services/widgetSync', () => ({
  syncShoppingWidgetData: jest.fn(() => Promise.resolve()),
}));

jest.mock('../../services/signalr', () => ({
  sendPresenceNotification: jest.fn(() => Promise.resolve()),
}));

const mockItem = {
  id: 'item1',
  name: 'Milk',
  quantity: 1,
  unit: 'un',
  isChecked: false,
  profileId: 'prof1',
  tagId: 'tag-geral',
};

function renderPage() {
  return render(
    <SnackbarProvider>
      <ShoppingListPage profileId="prof1" />
    </SnackbarProvider>
  );
}

describe('ShoppingListPage', () => {
  beforeEach(() => {
    jest.clearAllMocks();
    window.scrollTo = jest.fn();
  });

  it('persiste a marcação NO TOQUE, sem esperar a saída do modo compras (D6)', async () => {
    (shoppingApi.getAll as jest.Mock).mockResolvedValue([mockItem]);
    (shoppingApi.setChecked as jest.Mock).mockResolvedValue(undefined);

    renderPage();

    await waitFor(() => expect(screen.getByText('Milk')).toBeInTheDocument());
    expect(shoppingApi.getAll).toHaveBeenCalledTimes(1);

    // A lista NÃO expõe checkbox: marcar é exclusivo do modo compras (Start Shopping).
    expect(screen.queryByRole('checkbox')).toBeNull();

    fireEvent.click(screen.getByText(/checklist\.startShopping/));
    fireEvent.click(await screen.findByText('Milk'));

    // Antes a marcação ficava só na memória do dispositivo até sair — o outro comprador não
    // enxergava nada. Agora vai ao servidor no ato, por PATCH só da flag (o PUT completo
    // sobrescrevia preço/categoria editados pelo outro comprador).
    await waitFor(() => expect(shoppingApi.setChecked).toHaveBeenCalledTimes(1));
    expect(shoppingApi.setChecked).toHaveBeenCalledWith('item1', true);
    expect(shoppingApi.update).not.toHaveBeenCalled();
  });

  it('faz rollback do item ao falhar a marcação (R2-F1)', async () => {
    (shoppingApi.getAll as jest.Mock).mockResolvedValue([mockItem]);
    (shoppingApi.setChecked as jest.Mock).mockRejectedValue(new Error('boom'));

    renderPage();

    await waitFor(() => expect(screen.getByText('Milk')).toBeInTheDocument());

    fireEvent.click(screen.getByText(/checklist\.startShopping/));
    fireEvent.click(await screen.findByText('Milk'));

    await waitFor(() => expect(screen.getByText(/list\.updateError/)).toBeInTheDocument());
    expect(screen.getByText('Milk')).toBeInTheDocument();
  });

  it('finalizar manda só os marcados e NÃO remove os pendentes por padrão (D7)', async () => {
    const outro = { ...mockItem, id: 'item2', name: 'Bread' };
    (shoppingApi.getAll as jest.Mock).mockResolvedValue([mockItem, outro]);
    (shoppingApi.setChecked as jest.Mock).mockResolvedValue(undefined);

    renderPage();
    await waitFor(() => expect(screen.getByText('Milk')).toBeInTheDocument());

    fireEvent.click(screen.getByText(/checklist\.startShopping/));
    fireEvent.click(await screen.findByText('Milk'));
    await waitFor(() => expect(shoppingApi.setChecked).toHaveBeenCalled());

    fireEvent.click(screen.getByText(/list\.finishList/));
    // Com pendentes, o modal pergunta — e "Manter na lista" é a opção padrão.
    fireEvent.click(await screen.findByText(/finishModal\.keepUnchecked/));

    await waitFor(() => expect(shoppingApi.finish).toHaveBeenCalledTimes(1));
    expect(shoppingApi.finish).toHaveBeenCalledWith(null, ['item1'], false);
  });
});
