import { WorkoutSplit } from '../../types';
import { request } from './core';

export const workoutsApi = {
  getSplits: (): Promise<WorkoutSplit[]> => request('/workouts/splits'),
  createSplit: (split: WorkoutSplit): Promise<WorkoutSplit> =>
    request('/workouts/splits', { method: 'POST', body: split }),
  updateSplit: (id: string, split: WorkoutSplit): Promise<WorkoutSplit> =>
    request(`/workouts/splits/${id}`, { method: 'PUT', body: split }),
  /** Ordem completa (todos os ids, do topo para baixo); o servidor recusa lista incompleta. */
  reorder: (orderedIds: string[]): Promise<WorkoutSplit[]> =>
    request('/workouts/splits/order', { method: 'PUT', body: { orderedIds } }),
  deleteSplit: (id: string): Promise<void> => request(`/workouts/splits/${id}`, { method: 'DELETE' }),
};
