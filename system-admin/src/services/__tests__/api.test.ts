import { describe, test, expect, vi, beforeEach } from 'vitest';
import { authFetch } from '../authFetch';
import { loginUser, fetchDbStats } from '../api';

vi.mock('../authFetch', () => ({
  authFetch: vi.fn(),
  API_BASE: 'http://test.local/api/v1',
}));

const mockedFetch = vi.mocked(authFetch);

function jsonResponse(body: unknown, status = 200): Response {
  return new Response(JSON.stringify(body), {
    status,
    headers: { 'content-type': 'application/json' },
  });
}

function htmlResponse(status: number): Response {
  return new Response('<html><body>Bad Gateway</body></html>', {
    status,
    headers: { 'content-type': 'text/html' },
  });
}

beforeEach(() => mockedFetch.mockReset());

describe('api.loginUser', () => {
  test('retorna o payload no sucesso', async () => {
    mockedFetch.mockResolvedValue(jsonResponse({ user: { email: 'a@b.com' }, token: 'jwt-token' }));
    const res = await loginUser('a@b.com', 'senha');
    expect(res.token).toBe('jwt-token');
  });

  test('lança a mensagem rica do corpo JSON quando o backend retorna erro', async () => {
    mockedFetch.mockResolvedValue(jsonResponse({ message: 'Credenciais inválidas' }, 401));
    await expect(loginUser('a@b.com', 'senha')).rejects.toThrow('Credenciais inválidas');
  });

  test('R18-QA2: resposta não-JSON (ex.: HTML de gateway) não quebra o parse e preserva o status', async () => {
    mockedFetch.mockResolvedValue(htmlResponse(502));
    await expect(loginUser('a@b.com', 'senha')).rejects.toThrow('HTTP 502');
  });
});

describe('api.fetchDbStats', () => {
  test('retorna null quando a resposta não é ok', async () => {
    mockedFetch.mockResolvedValue(htmlResponse(500));
    expect(await fetchDbStats()).toBeNull();
  });
});
