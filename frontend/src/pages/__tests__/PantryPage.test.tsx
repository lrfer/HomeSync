import { render, screen, fireEvent, waitFor } from '@testing-library/react';
import PantryPage from '../PantryPage';
import { SnackbarProvider } from '../../context/SnackbarContext';
import { pantryApi } from '../../services/api';

jest.mock('../../services/api', () => ({
  pantryApi: {
    getAll: jest.fn(),
    getExpiring: jest.fn(() => Promise.resolve([])),
    create: jest.fn(),
    update: jest.fn(),
    delete: jest.fn(),
    crowdsource: jest.fn(() => Promise.resolve({})),
    parseProductOcr: jest.fn(),
    lookupNutrition: jest.fn(),
  },
  // AutocompleteInput importa shoppingApi do mesmo índice
  shoppingApi: {
    getSuggestions: jest.fn(() => Promise.resolve([])),
  },
}));

jest.mock('react-i18next', () => ({
  useTranslation: () => ({ t: (key: string) => key }),
}));

jest.mock('../../services/offlineSync', () => ({
  isOnline: jest.fn(() => true),
  getLocalPantry: jest.fn(() => Promise.resolve([])),
  setLocalPantry: jest.fn(() => Promise.resolve()),
}));

describe('PantryPage — correção de macros (R22-F1)', () => {
  beforeEach(() => {
    jest.clearAllMocks();
  });

  it('ATUALIZA o item existente ao corrigir macros genéricos (não cria duplicata)', async () => {
    const genericItem = {
      id: 'p1',
      name: 'Arroz',
      quantity: 2,
      unit: 'kg',
      type: 'Food',
      isGenericMacros: true,
      barcode: '',
      matchPatterns: [],
      macrosPer100: { calories: 130, carbs: 28, proteins: 2.7, fats: 0.3 },
      profileId: 'prof1',
    };

    (pantryApi.getAll as jest.Mock).mockResolvedValue([genericItem]);
    (pantryApi.update as jest.Mock).mockResolvedValue(undefined);
    (pantryApi.create as jest.Mock).mockResolvedValue(genericItem);

    render(
      <SnackbarProvider>
        <PantryPage profileId="prof1" />
      </SnackbarProvider>
    );

    // Abre o estoque para acessar o selo "Genérico"
    fireEvent.click(await screen.findByText('page.showStock'));

    // Clica no selo "Genérico" → abre o formulário em modo de correção
    fireEvent.click(await screen.findByText('stock.genericMacrosLabel'));

    // O formulário abre já preenchido (quantidade veio do item); submete
    fireEvent.click(await screen.findByText('form.submitBtn'));

    await waitFor(() => expect(pantryApi.update).toHaveBeenCalledTimes(1));

    // Atualiza o MESMO id, marcando como não-genérico, sem criar novo item
    expect(pantryApi.update).toHaveBeenCalledWith(
      'p1',
      expect.objectContaining({ id: 'p1', isGenericMacros: false })
    );
    expect(pantryApi.create).not.toHaveBeenCalled();
  });

  it('CRIA um item novo quando não há edição em curso', async () => {
    (pantryApi.getAll as jest.Mock).mockResolvedValue([]);
    (pantryApi.create as jest.Mock).mockResolvedValue({ id: 'new' });

    render(
      <SnackbarProvider>
        <PantryPage profileId="prof1" />
      </SnackbarProvider>
    );

    // Abre o formulário de novo item
    fireEvent.click(await screen.findByText('page.newItem'));

    // Preenche nome (Autocomplete) e quantidade — mínimos para submeter
    const nameInput = document.querySelector('input[autocomplete="off"]') as HTMLInputElement;
    fireEvent.change(nameInput, { target: { value: 'Feijão' } });
    const qtyInput = screen.getByPlaceholderText('form.qtyPlaceholder') as HTMLInputElement;
    fireEvent.change(qtyInput, { target: { value: '3' } });

    fireEvent.click(await screen.findByText('form.submitBtn'));

    await waitFor(() => expect(pantryApi.create).toHaveBeenCalledTimes(1));
    expect(pantryApi.update).not.toHaveBeenCalled();
  });
});
