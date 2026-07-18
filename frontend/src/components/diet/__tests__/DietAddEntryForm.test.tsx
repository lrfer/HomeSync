import { render, screen, fireEvent, waitFor } from '@testing-library/react';
import { DietAddEntryForm } from '../DietAddEntryForm';
import type { PantryItem } from '../../../types';

jest.mock('react-i18next', () => ({
  useTranslation: () => ({ t: (key: string) => key }),
}));

const addEntry = jest.fn().mockResolvedValue(undefined);
jest.mock('../../../services/api', () => ({
  dietApi: { addEntry: (...a: unknown[]) => addEntry(...a), ocrNutrition: jest.fn() },
  pantryApi: { deduct: jest.fn() },
}));
jest.mock('../../../context/SnackbarContext', () => ({
  useSnackbar: () => ({ showSnackbar: jest.fn() }),
}));

// Item de dispensa SEM macrosPer100 (higiene/limpeza, ou comida nunca enriquecida).
const pantryWithoutMacros: PantryItem[] = [
  { id: 'p1', name: 'Sabão em pó', quantity: 1, unit: 'kg', type: 'Cleaning' } as PantryItem,
];

const baseProps = {
  recipes: [],
  pantryItems: pantryWithoutMacros,
  date: '2026-07-18',
  onEntryAdded: jest.fn(),
  alert: jest.fn(),
};

describe('DietAddEntryForm', () => {
  it('envia item da dispensa sem macros (macros não são obrigatórias fora do modo manual)', async () => {
    render(<DietAddEntryForm {...baseProps} />);

    fireEvent.click(screen.getByText('form.typePantry'));
    fireEvent.change(screen.getByRole('combobox'), { target: { value: 'p1' } });

    fireEvent.click(screen.getByText('form.submitBtn'));

    await waitFor(() => expect(addEntry).toHaveBeenCalled());
    const [, entry] = addEntry.mock.calls[0] as [string, { title: string }];
    expect(entry.title).toBe('Sabão em pó');
  });
});
