import { DietLog, DietEntry } from '../../types';
import { request, makeTimeoutSignal, OCR_TIMEOUT_MS } from './core';

export const dietApi = {
  getByDate: (date: string): Promise<DietLog> =>
    request(`/diet/${date}`),
  getByRange: (from: string, to: string): Promise<DietLog[]> =>
    request(`/diet/range?from=${from}&to=${to}`),
  addEntry: (date: string, entry: DietEntry): Promise<DietLog> =>
    request(`/diet/${date}/entries`, { method: 'POST', body: entry }),
  upsert: (dietLog: DietLog): Promise<DietLog> => request('/diet', { method: 'PUT', body: dietLog }),
  delete: (id: string): Promise<void> => request(`/diet/${id}`, { method: 'DELETE' }),
  ocrNutrition: (file: File): Promise<{ success: boolean; data: { name: string; unit: string; macros: { calories: number; carbs: number; proteins: number; fats: number } } }> => {
    const formData = new FormData();
    formData.append('file', file);
    // Timeout próprio (60s): o OCR demora mais que o default de 12s (R19-A2).
    return request('/diet/ocr-nutrition', { method: 'POST', body: formData, signal: makeTimeoutSignal(OCR_TIMEOUT_MS) });
  },
};
