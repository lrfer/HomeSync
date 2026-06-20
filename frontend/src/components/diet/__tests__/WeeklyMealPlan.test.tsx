import { render, screen } from '@testing-library/react';
import { WeeklyMealPlan } from '../WeeklyMealPlan';
import type { MealPlan } from '../../../types';

// i18n: t ecoa a chave (suficiente para smoke/regressão de layout).
jest.mock('react-i18next', () => ({
  useTranslation: () => ({ t: (key: string) => key }),
}));

jest.mock('../../../services/api', () => ({
  mealPlanApi: { upsert: jest.fn(), getShoppingList: jest.fn() },
}));
jest.mock('../../../context/SnackbarContext', () => ({
  useSnackbar: () => ({ showSnackbar: jest.fn() }),
}));

const baseProps = {
  weeklyPlan: null as MealPlan | null,
  plannerLoading: false,
  weekStart: '2026-06-15',
  setWeekStart: jest.fn(),
  recipes: [],
  calorieGoal: 2000,
  profileId: null,
  aiGenerating: false,
  onGenerateAiPlan: jest.fn(),
  onDeleteMeal: jest.fn(),
  onClearPlan: jest.fn(),
  onPlanChanged: jest.fn(),
};

describe('WeeklyMealPlan — layout em grid (regressão R9-F1)', () => {
  it('aplica a classe utilitária "grid" no container (className interpolada corretamente)', () => {
    const { container } = render(<WeeklyMealPlan {...baseProps} />);

    // Antes do fix, a template-literal não interpolava o ternário e a className
    // virava a string literal `showAddPlanForm ? "grid grid-3" : "grid" ...`,
    // de modo que NENHUM elemento recebia a classe `grid`.
    expect(container.querySelector('.grid')).not.toBeNull();
  });

  it('nunca renderiza o token literal do ternário como className', () => {
    const { container } = render(<WeeklyMealPlan {...baseProps} />);
    expect(container.innerHTML).not.toContain('showAddPlanForm ?');
    // título do quadro deve renderizar normalmente
    expect(screen.getByText('planner.boardTitle')).toBeInTheDocument();
  });
});
