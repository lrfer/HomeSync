import { ShoppingItem } from '../../types';
import { request } from './core';

export const shoppingApi = {
  getAll: (): Promise<ShoppingItem[]> =>
    request('/shopping'),
  create: (item: ShoppingItem): Promise<ShoppingItem> => request('/shopping', { method: 'POST', body: item }),
  createBatch: (items: ShoppingItem[]): Promise<void> => request('/shopping/batch', { method: 'POST', body: items }),
  update: (id: string, item: ShoppingItem): Promise<void> => request(`/shopping/${id}`, { method: 'PUT', body: item }),
  delete: (id: string): Promise<void> => request(`/shopping/${id}`, { method: 'DELETE' }),
  getLastPrice: (name: string): Promise<number | null> =>
    request(`/shopping/suggested-price?name=${encodeURIComponent(name)}`),
  getExpenses: (from: string, to: string): Promise<{ totalSpent: number, items: ShoppingItem[] }> =>
    request(`/shopping/expenses?from=${from}&to=${to}`),
  clearCompleted: (): Promise<void> =>
    request('/shopping/completed', { method: 'DELETE' }),
  parseReceiptOcr: (file: File): Promise<any> => {
    const formData = new FormData();
    formData.append('file', file);
    return request('/shopping/parse-receipt-ocr', { method: 'POST', body: formData });
  },
  getFamilyLogs: (familyId: string): Promise<any[]> => request(`/shopping/family/logs?familyId=${familyId}`),
  getSuggestions: (q: string): Promise<{ name: string; unit?: string }[]> => request(`/shopping/suggestions?q=${encodeURIComponent(q)}`),
  getMonthlyExpenses: (months = 6): Promise<{
    label: string;
    year: number;
    month: number;
    totalSpent: number;
    itemCount: number;
  }[]> => request(`/shopping/expenses/monthly?months=${months}`),
  getSmartSuggestions: (limit = 15): Promise<{
    name: string;
    timesBought: number;
    lastBoughtAt: string;
    daysSinceLastBought: number;
    estimatedPrice: number | null;
    unit: string;
  }[]> => request(`/shopping/smart-suggestions?limit=${limit}`),
  finish: (listName: string, checkedIds: string[]): Promise<void> =>
    request('/shopping/finish', { method: 'POST', body: { listName, checkedIds } }),
};
