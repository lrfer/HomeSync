import { User, Family } from '../../types';
import { request, getApiBase } from './core';
import { tryRefreshToken } from './authRefresh';

export const authApi = {
  login: async (email: string, password?: string | null): Promise<User> => {
    const res = await request<{ user: User, token: string, refreshToken?: string }>('/auth/login', { method: 'POST', body: { email, password } });
    if (!res) {
      throw new Error('Não foi possível conectar ao servidor. Verifique sua conexão de rede ou tente novamente mais tarde.');
    }
    if (res.token) localStorage.setItem('jwtToken', res.token);
    if (res.refreshToken) localStorage.setItem('refreshToken', res.refreshToken);
    return res.user;
  },
  register: async (email: string, password?: string | null, name?: string | null, familyCode?: string | null): Promise<User> => {
    const res = await request<{ user: User, token: string, refreshToken?: string }>('/auth/register', { method: 'POST', body: { email, password, name, familyCode } });
    if (!res) {
      throw new Error('Não foi possível registrar a conta. O servidor não respondeu ou está inacessível.');
    }
    if (res.token) localStorage.setItem('jwtToken', res.token);
    if (res.refreshToken) localStorage.setItem('refreshToken', res.refreshToken);
    return res.user;
  },
  forgotPassword: async (email: string): Promise<{ message: string }> => {
    const res = await request<{ message: string }>('/auth/forgot-password', { method: 'POST', body: { email } });
    if (!res) {
      throw new Error('Não foi possível processar a redefinição de senha. O servidor não respondeu.');
    }
    return res;
  },
  /**
   * R22-F2: existia no backend (`POST /auth/reset-password`) e NADA no front chamava — não havia
   * nem rota `/reset-password`, então o link do e-mail caía na tela de login e o token se perdia.
   * Recuperação de conta era um beco sem saída.
   */
  resetPassword: async (token: string, newPassword: string): Promise<{ message: string }> => {
    const res = await request<{ message: string }>('/auth/reset-password', { method: 'POST', body: { token, newPassword } });
    if (!res) {
      throw new Error('Não foi possível redefinir a senha. O servidor não respondeu.');
    }
    return res;
  },
  /**
   * R22-S5: o endpoint existe e revoga o refresh token, mas o front nunca chamava — "sair"
   * apagava o localStorage e deixava um refresh token VÁLIDO POR 30 DIAS no servidor.
   * Best-effort: se a rede falhar, o logout local acontece de qualquer forma.
   */
  logout: async (refreshToken: string): Promise<void> => {
    try {
      await request('/auth/logout', { method: 'POST', body: { refreshToken } });
    } catch {
      /* sessão local é encerrada mesmo sem confirmação do servidor */
    }
  },
  googleLogin: async (idToken: string, email: string, name: string): Promise<User> => {
    const res = await request<{ user: User, token: string, refreshToken?: string }>('/auth/google-login', { method: 'POST', body: { idToken, email, name } });
    if (!res) {
      throw new Error('Não foi possível realizar o login com o Google. O servidor está offline ou inacessível.');
    }
    if (res.token) localStorage.setItem('jwtToken', res.token);
    if (res.refreshToken) localStorage.setItem('refreshToken', res.refreshToken);
    return res.user;
  },
  createFamily: async (name: string): Promise<Family> => {
    const family = await request<Family>('/auth/create-family', { method: 'POST', body: { name } });
    await tryRefreshToken(getApiBase(), { jwtKey: 'jwtToken', refreshKey: 'refreshToken' });
    return family;
  },
  joinFamily: async (familyCode: string): Promise<User> => {
    const user = await request<User>('/auth/join-family', { method: 'POST', body: { familyCode } });
    await tryRefreshToken(getApiBase(), { jwtKey: 'jwtToken', refreshKey: 'refreshToken' });
    return user;
  },
  getFamilyMembers: (familyId: string): Promise<User[]> => request(`/auth/family-members/${familyId}`),
  updateMemberRole: (id: string, role: string, allowedTabs: string[]): Promise<void> => request(`/auth/update-member-role/${id}`, { method: 'PUT', body: { role, allowedTabs } }),
  getAllUsers: (): Promise<User[]> => request(`/auth/users`),
  getFamily: (familyId: string): Promise<Family> => request(`/auth/family/${familyId}`),
  getUser: (id: string): Promise<User> => request(`/auth/user/${id}`),
  removeFromFamily: (id: string): Promise<void> => request(`/auth/remove-from-family/${id}`, { method: 'PUT' }),
  changePassword: (currentPassword: string, newPassword: string): Promise<{ success: boolean, message: string }> => request('/auth/change-password', { method: 'PUT', body: { currentPassword, newPassword } }),
  deleteAccount: (password: string): Promise<void> => request('/auth/delete-account', { method: 'DELETE', body: { password } }),
  exportData: async (): Promise<void> => {
    const data = await request('/auth/export-data');
    const blob = new Blob([JSON.stringify(data, null, 2)], { type: 'application/json' });
    const url = window.URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = `homesync-user-data-${new Date().toISOString().split('T')[0]}.json`;
    document.body.appendChild(a);
    a.click();
    document.body.removeChild(a);
    window.URL.revokeObjectURL(url);
  },
  leaveFamily: (): Promise<User> => request('/auth/leave-family', { method: 'PUT' })
};
