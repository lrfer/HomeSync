import { MealPlan, PlannerShoppingItem } from '../../types';
import { request } from './core';

export const mealPlanApi = {
  getByWeek: (weekStart: string): Promise<MealPlan> =>
    request(`/diet/plan/${weekStart}`),
  upsert: (plan: MealPlan): Promise<MealPlan> => request('/diet/plan', { method: 'PUT', body: plan }),
  getShoppingList: (weekStart: string): Promise<PlannerShoppingItem[]> =>
    request(`/diet/plan/${weekStart}/shopping-list`),
  generateWeeklyPlan: (weekStart: string): Promise<MealPlan> =>
    request(`/diet/plan/${weekStart}/generate-ai`, { method: 'POST' }),
  delete: (id: string): Promise<void> => request(`/diet/plan/${id}`, { method: 'DELETE' }),
};
