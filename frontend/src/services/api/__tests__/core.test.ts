import { request, mapErrorResponse, buildHeaders, cacheGetResult, logApiError, getApiBase, makeTimeoutSignal, endSession } from '../core';
import { tryRefreshToken } from '../authRefresh';
import { isOnline, clearOfflineCaches, clearAllOfflineData } from '../../offlineSync';
import { getOfflineFallback, handleOfflineMutation } from '../offlineInterceptor';

// Mock dependencies
jest.mock('../authRefresh', () => ({
  tryRefreshToken: jest.fn(),
}));
jest.mock('../offlineInterceptor', () => ({
  getOfflineFallback: jest.fn(),
  handleOfflineMutation: jest.fn(),
}));
jest.mock('../../offlineSync', () => ({
  isOnline: jest.fn(() => true),
  setLocalRecipes: jest.fn(),
  setLocalPantry: jest.fn(),
  setLocalShopping: jest.fn(),
  clearOfflineCaches: jest.fn(async () => {}),
  clearAllOfflineData: jest.fn(async () => {}),
}));
jest.mock('../../../utils/platform', () => ({
  isCapacitor: jest.fn(() => false),
}));
jest.mock('../../../i18n', () => ({
  t: jest.fn((key: string, options: Record<string, unknown> | undefined) => options?.defaultValue || key),
}));
jest.mock('../../logger', () => ({
  sendLog: jest.fn(() => Promise.resolve()),
}));

describe('core.ts unit tests', () => {
  beforeEach(() => {
    jest.clearAllMocks();
    (global.fetch as jest.Mock).mockClear();
    localStorage.clear();
  });

  describe('buildHeaders', () => {
    it('should include Authorization header if token is provided', () => {
      const headers = buildHeaders({}, 'my-token');
      expect(headers['Authorization']).toBe('Bearer my-token');
    });

    it('should set Content-Type to application/json by default', () => {
      const headers = buildHeaders({}, null);
      expect(headers['Content-Type']).toBe('application/json');
    });

    it('should preserve provided headers', () => {
      const headers = buildHeaders({ headers: { 'X-Custom': '123' } }, null);
      expect(headers['X-Custom']).toBe('123');
    });
  });

  describe('request', () => {
    it('should return JSON on successful response', async () => {
      const mockData = { id: 1, name: 'Test' };
      (global.fetch as jest.Mock).mockResolvedValueOnce({
        ok: true,
        status: 200,
        json: async () => mockData,
        clone: function() { return this; },
        headers: new Headers(),
      });

      const result = await request('/test-endpoint');
      expect(result).toEqual(mockData);
      expect(global.fetch).toHaveBeenCalledWith(expect.stringContaining('/test-endpoint'), expect.any(Object));
    });

    it('should attempt refresh token on 401 response', async () => {
      // First call returns 401
      (global.fetch as jest.Mock).mockResolvedValueOnce({
        ok: false,
        status: 401,
        headers: new Headers(),
      });

      // authRefresh returns a new token
      (tryRefreshToken as jest.Mock).mockResolvedValueOnce('new-token');

      // Second call returns 200
      const mockData = { id: 2, name: 'Retry' };
      (global.fetch as jest.Mock).mockResolvedValueOnce({
        ok: true,
        status: 200,
        json: async () => mockData,
        clone: function() { return this; },
        headers: new Headers(),
      });

      const result = await request('/protected');
      expect(result).toEqual(mockData);
      expect(tryRefreshToken).toHaveBeenCalled();
      expect(global.fetch).toHaveBeenCalledTimes(2);
    });

    it('should throw error and clear localStorage if refresh fails on 401', async () => {
      localStorage.setItem('jwtToken', 'old');
      localStorage.setItem('currentUser', 'user');

      (global.fetch as jest.Mock).mockResolvedValueOnce({
        ok: false,
        status: 401,
        headers: new Headers(),
      });

      (tryRefreshToken as jest.Mock).mockResolvedValueOnce(null); // refresh failed

      await expect(request('/protected')).rejects.toThrow('Sessão expirada. Por favor, faça login novamente.');
      
      expect(localStorage.getItem('jwtToken')).toBeNull();
      expect(localStorage.getItem('currentUser')).toBeNull();
    });

    it('should throw mapped error on 400 response', async () => {
      (global.fetch as jest.Mock).mockResolvedValueOnce({
        ok: false,
        status: 400,
        json: async () => ({ message: 'Bad request from server' }),
        clone: function() { return this; },
        headers: new Headers(),
      });

      await expect(request('/bad-endpoint')).rejects.toThrow('Bad request from server');
    });

    it('should degrade a GET to the offline cache when fetch rejects (network error)', async () => {
      const cached = [{ id: '1', title: 'Cached' }];
      (getOfflineFallback as jest.Mock).mockResolvedValueOnce(cached);
      (global.fetch as jest.Mock).mockRejectedValueOnce(new Error('Failed to fetch'));
      const dispatchSpy = jest.spyOn(window, 'dispatchEvent');

      const result = await request('/recipes');

      expect(result).toEqual(cached);
      expect(getOfflineFallback).toHaveBeenCalledWith('/recipes');
      const evt = dispatchSpy.mock.calls
        .map(c => c[0] as Event)
        .find(e => e.type === 'backend-status-changed') as CustomEvent;
      expect(evt?.detail).toEqual({ available: false });
      dispatchSpy.mockRestore();
    });

    it('should degrade a mutation to the offline queue when fetch rejects', async () => {
      const queued = { id: 'temp_1', name: 'Leite' };
      (handleOfflineMutation as jest.Mock).mockResolvedValueOnce(queued);
      (global.fetch as jest.Mock).mockRejectedValueOnce(new Error('Failed to fetch'));

      const result = await request('/pantry', { method: 'POST', body: { name: 'Leite' } });

      expect(result).toEqual(queued);
      expect(handleOfflineMutation).toHaveBeenCalledWith('/pantry', 'POST', { name: 'Leite' });
    });

    // Item criado offline ainda não sincronizado: o servidor não conhece o id `temp_` (responde
    // 400 no guard de GUID, e o replay descartaria a alteração como erro permanente).
    it('should queue a mutation on a temp_ id instead of hitting the server, even when online', async () => {
      (isOnline as jest.Mock).mockReturnValue(true);
      const queued = { id: 'temp_abc', isChecked: true };
      (handleOfflineMutation as jest.Mock).mockResolvedValueOnce(queued);

      const result = await request('/shopping/temp_abc', { method: 'PUT', body: { isChecked: true } });

      expect(result).toEqual(queued);
      expect(handleOfflineMutation).toHaveBeenCalledWith('/shopping/temp_abc', 'PUT', { isChecked: true });
      expect(global.fetch).not.toHaveBeenCalled();
    });

    it('should NOT treat a normal GUID id as a temp id', async () => {
      (isOnline as jest.Mock).mockReturnValue(true);
      (global.fetch as jest.Mock).mockResolvedValueOnce({
        ok: true, status: 204, headers: { get: () => null },
      });

      await request('/shopping/dd09b8f5-0a58-4fbd-9949-91f4796a545e', { method: 'PUT', body: {} });

      expect(global.fetch).toHaveBeenCalled();
      expect(handleOfflineMutation).not.toHaveBeenCalled();
    });

    it('should degrade a GET to the offline cache on 503 from server', async () => {
      const cached = [{ id: '2' }];
      (getOfflineFallback as jest.Mock).mockResolvedValueOnce(cached);
      (global.fetch as jest.Mock).mockResolvedValueOnce({
        ok: false,
        status: 503,
        headers: new Headers(),
        clone: function () { return this; },
      });
      const dispatchSpy = jest.spyOn(window, 'dispatchEvent');

      const result = await request('/shopping');

      expect(result).toEqual(cached);
      expect(getOfflineFallback).toHaveBeenCalledWith('/shopping');
      const evt = dispatchSpy.mock.calls
        .map(c => c[0] as Event)
        .find(e => e.type === 'backend-status-changed') as CustomEvent;
      expect(evt?.detail).toEqual({ available: false });
      dispatchSpy.mockRestore();
    });

    it('should update permissions from headers on success', async () => {
      localStorage.setItem('currentUser', JSON.stringify({ role: 'User', allowedTabs: ['Dashboard'] }));

      (global.fetch as jest.Mock).mockResolvedValueOnce({
        ok: true,
        status: 200,
        json: async () => ({}),
        clone: function() { return this; },
        headers: new Headers({
          'X-User-Allowed-Tabs': 'Dashboard,Recipes',
          'X-User-Role': 'SystemAdmin'
        }),
      });

      await request('/test');

      const updatedUser = JSON.parse(localStorage.getItem('currentUser')!);
      expect(updatedUser.role).toBe('SystemAdmin');
      expect(updatedUser.allowedTabs).toEqual(['Dashboard', 'Recipes']);
    });
  });

  describe('mapErrorResponse', () => {
    it('should extract error message from standard json response', async () => {
      const response = {
        status: 400,
        clone: function() { return this; },
        json: async () => ({ message: 'Test error message' }),
      } as unknown as Response;

      const error = await mapErrorResponse(response, '/test', 'GET');
      expect(error.message).toBe('Test error message');
    });

    it('should fallback to HTML parsing error if response is not JSON', async () => {
      const response = {
        status: 500,
        clone: function() { return this; },
        json: async () => { throw new Error('Not JSON'); },
        text: async () => '<!doctype html><html><body>Error</body></html>',
      } as unknown as Response;

      const error = await mapErrorResponse(response, '/test', 'GET');
      expect(error.message).toBe('O servidor retornou uma resposta inválida (HTML). Verifique se o ngrok está ativo e se a URL da API está correta.');
    });
  });

  // R23-F1: um único ponto de encerramento de sessão, usado pelo botão Sair e pelo 401.
  describe('endSession', () => {
    const flush = () => new Promise(r => setTimeout(r, 0));

    it('revoga o refresh token com fetch cru e keepalive (não passa pelo interceptor offline)', async () => {
      localStorage.setItem('refreshToken', 'rt-123');
      (global.fetch as jest.Mock).mockResolvedValueOnce({ ok: true, status: 200 });

      endSession('logout');
      await flush();

      expect(global.fetch).toHaveBeenCalledWith(
        expect.stringContaining('/auth/logout'),
        expect.objectContaining({ method: 'POST', keepalive: true, body: JSON.stringify({ refreshToken: 'rt-123' }) })
      );
      expect(handleOfflineMutation).not.toHaveBeenCalled();
    });

    it('sem refresh token não chama o servidor', async () => {
      endSession('logout');
      await flush();
      expect(global.fetch).not.toHaveBeenCalled();
    });

    it('logout apaga caches E fila; expired preserva a fila do usuário', () => {
      endSession('logout');
      expect(clearAllOfflineData).toHaveBeenCalledTimes(1);
      expect(clearOfflineCaches).not.toHaveBeenCalled();

      jest.clearAllMocks();
      endSession('expired');
      expect(clearOfflineCaches).toHaveBeenCalledTimes(1);
      expect(clearAllOfflineData).not.toHaveBeenCalled();
    });

    it('remove todas as chaves de sessão do localStorage', () => {
      ['currentUser', 'jwtToken', 'jwtToken:refreshedAt', 'refreshToken', 'activeProfileId']
        .forEach(k => localStorage.setItem(k, 'x'));
      endSession('expired');
      ['currentUser', 'jwtToken', 'jwtToken:refreshedAt', 'refreshToken', 'activeProfileId']
        .forEach(k => expect(localStorage.removeItem).toHaveBeenCalledWith(k));
    });

    it('falha de rede na revogação não lança', async () => {
      localStorage.setItem('refreshToken', 'rt-1');
      (global.fetch as jest.Mock).mockRejectedValueOnce(new Error('offline'));
      expect(() => endSession('logout')).not.toThrow();
      await flush();
    });
  });

  describe('makeTimeoutSignal', () => {
    it('returns undefined or an AbortSignal without throwing (degrada sem AbortSignal.timeout)', () => {
      let signal: AbortSignal | undefined;
      expect(() => { signal = makeTimeoutSignal(1000); }).not.toThrow();
      expect(signal === undefined || signal instanceof AbortSignal).toBe(true);
    });
  });
});
