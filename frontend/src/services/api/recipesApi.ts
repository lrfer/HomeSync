import { Recipe } from '../../types';
import { request } from './core';

export const recipesApi = {
  getAll: (): Promise<Recipe[]> =>
    request('/recipes').then((res: any) => res.items || res),
  getById: (id: string): Promise<Recipe> => request(`/recipes/${id}`),
  search: (q: string): Promise<Recipe[]> =>
    request(`/recipes/search?q=${encodeURIComponent(q)}`),
  getByCategory: (category: string): Promise<Recipe[]> =>
    request(`/recipes/category/${encodeURIComponent(category)}`),
  getByTags: (tags: string[]): Promise<Recipe[]> => {
    const params = tags.map(t => `tags=${encodeURIComponent(t)}`).join('&');
    return request(`/recipes/tags?${params}`);
  },
  getAvailable: (exactMatch: boolean = false): Promise<Recipe[]> =>
    request(`/recipes/available?exactMatch=${exactMatch}`),
  create: (recipe: Recipe): Promise<Recipe> => request('/recipes', { method: 'POST', body: recipe }),
  update: (id: string, recipe: Recipe): Promise<void> => request(`/recipes/${id}`, { method: 'PUT', body: recipe }),
  delete: (id: string): Promise<void> => request(`/recipes/${id}`, { method: 'DELETE' }),
  cook: (id: string, servings: number): Promise<any> =>
    request(`/recipes/${id}/cook?servings=${servings}`, { method: 'POST' })
};
