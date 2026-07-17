import { UserProfile } from '../../types';
import { request } from './core';

export const profilesApi = {
  getAll: (): Promise<UserProfile[]> => request('/profiles'),
  getById: (id: string): Promise<UserProfile> => request(`/profiles/${id}`),
  create: (profile: UserProfile): Promise<UserProfile> => request('/profiles', { method: 'POST', body: profile }),
  update: (id: string, profile: UserProfile): Promise<void> => request(`/profiles/${id}`, { method: 'PUT', body: profile }),
  delete: (id: string): Promise<void> => request(`/profiles/${id}`, { method: 'DELETE' }),
};
