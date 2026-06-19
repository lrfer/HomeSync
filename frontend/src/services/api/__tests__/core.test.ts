import { request, mapErrorResponse, buildHeaders, cacheGetResult, logApiError, getApiBase } from '../core';
import { tryRefreshToken } from '../authRefresh';
import { isOnline } from '../../offlineSync';

// Mock dependencies
jest.mock('../authRefresh', () => ({
  tryRefreshToken: jest.fn(),
}));
jest.mock('../../offlineSync', () => ({
  isOnline: jest.fn(() => true),
  setLocalRecipes: jest.fn(),
  setLocalPantry: jest.fn(),
  setLocalShopping: jest.fn(),
}));
jest.mock('../../../utils/platform', () => ({
  isCapacitor: jest.fn(() => false),
}));
jest.mock('../../../i18n', () => ({
  t: jest.fn((key: string, options: any) => options.defaultValue || key),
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
      } as any as Response;

      const error = await mapErrorResponse(response, '/test', 'GET');
      expect(error.message).toBe('Test error message');
    });

    it('should fallback to HTML parsing error if response is not JSON', async () => {
      const response = {
        status: 500,
        clone: function() { return this; },
        json: async () => { throw new Error('Not JSON'); },
        text: async () => '<!doctype html><html><body>Error</body></html>',
      } as any as Response;

      const error = await mapErrorResponse(response, '/test', 'GET');
      expect(error.message).toBe('O servidor retornou uma resposta inválida (HTML). Verifique se o ngrok está ativo e se a URL da API está correta.');
    });
  });
});
