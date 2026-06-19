import { DietLog } from '../../types';
import { request } from './core';

export const dietApi = {
  getByDate: (date: string): Promise<DietLog> =>
    request(`/diet/${date}`),
  getByRange: (from: string, to: string): Promise<DietLog[]> =>
    request(`/diet/range?from=${from}&to=${to}`),
  addEntry: (date: string, entry: any): Promise<DietLog> =>
    request(`/diet/${date}/entries`, { method: 'POST', body: entry }),
  upsert: (dietLog: DietLog): Promise<DietLog> => request('/diet', { method: 'PUT', body: dietLog }),
  delete: (id: string): Promise<void> => request(`/diet/${id}`, { method: 'DELETE' }),
  ocrNutrition: (file: File): Promise<{ success: boolean; data: { name: string; unit: string; macros: { calories: number; carbs: number; proteins: number; fats: number } } }> => {
    const formData = new FormData();
    formData.append('file', file);
    return request('/diet/ocr-nutrition', { method: 'POST', body: formData });
  },
};
