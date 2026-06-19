import { render, screen } from '@testing-library/react';
import { DietDiary } from '../DietDiary';
import type { MealPlanEntry } from '../../../types';

// i18n: t ecoa a chave; interpolações são ignoradas (suficiente para smoke/regressão).
jest.mock('react-i18next', () => ({
  useTranslation: () => ({ t: (key: string) => key }),
}));

// Dependências pesadas / de I/O substituídas por stubs.
jest.mock('../../../services/api', () => ({
  dietApi: { addEntry: jest.fn(), upsert: jest.fn() },
  recipesApi: { cook: jest.fn() },
}));
jest.mock('../../../context/SnackbarContext', () => ({
  useSnackbar: () => ({ showSnackbar: jest.fn() }),
}));
jest.mock('../DietMacroRings', () => ({ DietMacroRings: () => null }));
jest.mock('../DietAddEntryForm', () => ({ DietAddEntryForm: () => null }));
jest.mock('../../Modal', () => ({ Modal: () => null }));

const baseProps = {
  log: null,
  loading: false,
  date: '2026-06-19',
  setDate: jest.fn(),
  calorieGoal: 2000,
  totals: { calories: 0, carbs: 0, proteins: 0, fats: 0 },
  pantryItems: [],
  recipes: [],
  profileId: null,
  onEntryAdded: jest.fn(),
  onGoalSaved: jest.fn(),
};

describe('DietDiary — refeições planejadas (regressão R1.1)', () => {
  it('renderiza as refeições planejadas de hoje sem quebrar (entryTypeDisplay)', () => {
    const todaysPlannedMeals: MealPlanEntry[] = [
      { dayOfWeek: 5, mealType: 'Almoço', recipeTitle: 'Frango grelhado', servings: 2 },
    ];

    // Antes do fix, esta renderização lançava ReferenceError: entryTypeDisplay is not defined.
    render(<DietDiary {...baseProps} todaysPlannedMeals={todaysPlannedMeals} />);

    expect(screen.getByText('Frango grelhado')).toBeInTheDocument();
    // Rótulo do tipo de refeição resolvido via mealTypeLabel -> chave i18n.
    expect(screen.getByText(/planner\.mealTypes\.lunch/)).toBeInTheDocument();
  });

  it('não renderiza a seção de planejados quando a lista está vazia', () => {
    render(<DietDiary {...baseProps} todaysPlannedMeals={[]} />);
    expect(screen.queryByText('diary.plannedTodayTitle')).not.toBeInTheDocument();
  });
});
