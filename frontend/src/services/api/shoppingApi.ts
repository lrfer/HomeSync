import { ShoppingItem, NfceOcrResult, FamilyAuditLog, ExpensesResponse, PurchaseRecord, RecordPurchasePayload, ReplacePurchaseItemsPayload } from '../../types';
import { request, makeTimeoutSignal, OCR_TIMEOUT_MS } from './core';

export const shoppingApi = {
  getAll: (): Promise<ShoppingItem[]> =>
    request('/shopping'),
  create: (item: ShoppingItem): Promise<ShoppingItem> => request('/shopping', { method: 'POST', body: item }),
  createBatch: (items: ShoppingItem[]): Promise<void> => request('/shopping/batch', { method: 'POST', body: items }),
  update: (id: string, item: ShoppingItem): Promise<void> => request(`/shopping/${id}`, { method: 'PUT', body: item }),
  /**
   * Marca/desmarca sem mandar o item inteiro: o PUT com a cópia local sobrescrevia preço e
   * categoria que outro comprador tivesse acabado de editar.
   */
  setChecked: (id: string, isChecked: boolean): Promise<void> =>
    request(`/shopping/${id}/check`, { method: 'PATCH', body: { isChecked } }),
  /** Compra fora da lista (nota fiscal/OCR ou manual): abastece a despensa e grava o registro. */
  recordPurchase: (payload: RecordPurchasePayload): Promise<PurchaseRecord> =>
    request('/shopping/purchases', { method: 'POST', body: payload }),
  /** Resultado da conciliação com a nota: substitui as linhas da compra. Lista vazia apaga o registro. */
  replacePurchaseItems: (recordId: string, payload: ReplacePurchaseItemsPayload): Promise<void> =>
    request(`/shopping/purchases/${recordId}/items`, { method: 'PUT', body: payload }),
  delete: (id: string): Promise<void> => request(`/shopping/${id}`, { method: 'DELETE' }),
  getLastPrice: (name: string): Promise<number | null> =>
    request(`/shopping/suggested-price?name=${encodeURIComponent(name)}`),
  getExpenses: (from: string, to: string): Promise<ExpensesResponse> =>
    request(`/shopping/expenses?from=${from}&to=${to}`),
  /** Compras concluídas no período — um dia pode ter vários registros (D9). */
  getPurchases: (from: string, to: string): Promise<PurchaseRecord[]> =>
    request(`/shopping/purchases?from=${from}&to=${to}`),
  clearCompleted: (): Promise<void> =>
    request('/shopping/completed', { method: 'DELETE' }),
  parseReceiptOcr: (file: File): Promise<NfceOcrResult> => {
    const formData = new FormData();
    formData.append('file', file);
    // Timeout próprio (60s): o OCR demora mais que o default de 12s (R19-A2).
    return request('/shopping/parse-receipt-ocr', { method: 'POST', body: formData, signal: makeTimeoutSignal(OCR_TIMEOUT_MS) });
  },
  getFamilyLogs: (familyId: string): Promise<FamilyAuditLog[]> => request(`/shopping/family/logs?familyId=${familyId}`),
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
  /**
   * Finaliza a compra do escopo. `scopeTagId` nulo = lista inteira.
   * `removeUnchecked` é opt-in: por padrão o que não foi marcado PERMANECE na lista (D7).
   */
  finish: (scopeTagId: string | null, checkedIds: string[], removeUnchecked = false): Promise<void> =>
    request('/shopping/finish', { method: 'POST', body: { scopeTagId, checkedIds, removeUnchecked } }),
};
