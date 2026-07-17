import { PantryItem, ProductOcrResult, NutritionLookupResult } from '../../types';
import { request, makeTimeoutSignal, OCR_TIMEOUT_MS } from './core';

export const pantryApi = {
  getAll: (): Promise<PantryItem[]> =>
    request('/pantry'),
  getById: (id: string): Promise<PantryItem> => request(`/pantry/${id}`),
  getExpiring: (days: number = 3): Promise<PantryItem[]> =>
    request(`/pantry/expiring?days=${days}`),
  create: (item: PantryItem): Promise<PantryItem> => request('/pantry', { method: 'POST', body: item }),
  update: (id: string, item: PantryItem): Promise<void> => request(`/pantry/${id}`, { method: 'PUT', body: item }),
  deduct: (id: string, quantity: number): Promise<void> => request(`/pantry/${id}/deduct?quantity=${quantity}`, { method: 'PATCH' }),
  delete: (id: string): Promise<void> => request(`/pantry/${id}`, { method: 'DELETE' }),
  parseProductOcr: (file: File): Promise<ProductOcrResult> => {
    const formData = new FormData();
    formData.append('file', file);
    // Timeout próprio (60s): o OCR demora mais que o default de 12s (R19-A2).
    return request('/pantry/parse-product-ocr', { method: 'POST', body: formData, signal: makeTimeoutSignal(OCR_TIMEOUT_MS) });
  },
  lookupNutrition: (barcode?: string, name?: string): Promise<NutritionLookupResult> => {
    const params = new URLSearchParams();
    if (barcode) params.append('barcode', barcode);
    if (name) params.append('name', name);
    return request(`/pantry/lookup-nutrition?${params.toString()}`);
  },
  crowdsource: (data: { barcode: string; name: string; brand: string; calories: number; carbs: number; proteins: number; fats: number; fiber: number; sodium: number }): Promise<unknown> =>
    request('/pantry/crowdsource', { method: 'POST', body: data })
};
