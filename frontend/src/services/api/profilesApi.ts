import { request } from './core';

export const profilesApi = {
  getAll: (): Promise<any[]> => request('/profiles'),
  getById: (id: string): Promise<any> => request(`/profiles/${id}`),
  create: (profile: any): Promise<any> => request('/profiles', { method: 'POST', body: profile }),
  update: (id: string, profile: any): Promise<void> => request(`/profiles/${id}`, { method: 'PUT', body: profile }),
  delete: (id: string): Promise<void> => request(`/profiles/${id}`, { method: 'DELETE' }),
};
