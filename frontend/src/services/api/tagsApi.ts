import { Tag } from '../../types';
import { request } from './core';

export const tagsApi = {
  /** Árvore do perfil no escopo — principais com suas subtags e o contador de itens ativos. */
  getTree: (scope = 'shopping'): Promise<Tag[]> => request(`/tags?scope=${encodeURIComponent(scope)}`),

  /**
   * Idempotente: se a tag já existir (mesmo nome, mesmo pai, ignorando caixa), devolve a
   * existente. Sem `parentId`, o nome aceita o caminho inline "mercado/carne".
   */
  create: (name: string, parentId?: string | null, scope = 'shopping'): Promise<Tag> =>
    request('/tags', { method: 'POST', body: { name, parentId: parentId ?? null, scope } }),

  rename: (id: string, name: string): Promise<void> =>
    request(`/tags/${id}`, { method: 'PUT', body: { name } }),

  /** Os itens do ramo são realocados (subtag → principal, principal → Geral). */
  delete: (id: string): Promise<void> => request(`/tags/${id}`, { method: 'DELETE' }),
};
