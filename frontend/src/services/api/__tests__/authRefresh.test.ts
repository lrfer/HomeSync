// R19-B4: refresh com rotação de token é de uso ÚNICO — duas abas com 401 simultâneo não
// podem queimar o mesmo refresh token (a detecção de reuso do backend revoga a cadeia toda).
// Além do lock (Web Locks/promise por aba), a "janela de refresh recente" faz a aba perdedora
// reusar o JWT que a vencedora acabou de gravar, em vez de chamar /auth/refresh de novo.

import { tryRefreshToken } from '../authRefresh';

const TOKENS = { jwtKey: 'jwtToken', refreshKey: 'refreshToken' };

describe('tryRefreshToken', () => {
  it('sem refresh token no storage: retorna null sem chamar a API', async () => {
    const result = await tryRefreshToken('/api/v1', TOKENS);

    expect(result).toBeNull();
    expect(global.fetch).not.toHaveBeenCalled();
  });

  it('refresh com sucesso: grava JWT novo, refresh token rotacionado e o timestamp da renovação', async () => {
    localStorage.setItem('refreshToken', 'rt-antigo');
    (global.fetch as jest.Mock).mockResolvedValueOnce({
      ok: true,
      json: async () => ({ token: 'jwt-novo', refreshToken: 'rt-novo' }),
    });

    const result = await tryRefreshToken('/api/v1', TOKENS);

    expect(result).toBe('jwt-novo');
    expect(localStorage.setItem).toHaveBeenCalledWith('jwtToken', 'jwt-novo');
    expect(localStorage.setItem).toHaveBeenCalledWith('refreshToken', 'rt-novo');
    expect(localStorage.setItem).toHaveBeenCalledWith('jwtToken:refreshedAt', expect.any(String));
  });

  it('JWT renovado há poucos segundos (outra aba): reusa o token do storage SEM queimar o refresh token', async () => {
    localStorage.setItem('jwtToken', 'jwt-da-outra-aba');
    localStorage.setItem('refreshToken', 'rt-atual');
    localStorage.setItem('jwtToken:refreshedAt', String(Date.now() - 2000));

    const result = await tryRefreshToken('/api/v1', TOKENS);

    expect(result).toBe('jwt-da-outra-aba');
    expect(global.fetch).not.toHaveBeenCalled();
  });

  it('renovação antiga (fora da janela): faz o refresh normalmente', async () => {
    localStorage.setItem('jwtToken', 'jwt-velho');
    localStorage.setItem('refreshToken', 'rt-atual');
    localStorage.setItem('jwtToken:refreshedAt', String(Date.now() - 60_000));
    (global.fetch as jest.Mock).mockResolvedValueOnce({
      ok: true,
      json: async () => ({ token: 'jwt-novo' }),
    });

    const result = await tryRefreshToken('/api/v1', TOKENS);

    expect(result).toBe('jwt-novo');
    expect(global.fetch).toHaveBeenCalledTimes(1);
  });

  it('resposta não-ok: retorna null sem gravar tokens', async () => {
    localStorage.setItem('refreshToken', 'rt-revogado');
    (global.fetch as jest.Mock).mockResolvedValueOnce({ ok: false, status: 401 });

    const result = await tryRefreshToken('/api/v1', TOKENS);

    expect(result).toBeNull();
    expect(localStorage.setItem).not.toHaveBeenCalledWith('jwtToken', expect.anything());
  });

  it('duas chamadas concorrentes na MESMA aba compartilham um único POST /auth/refresh', async () => {
    localStorage.setItem('refreshToken', 'rt-atual');
    let resolveFetch: (v: unknown) => void;
    (global.fetch as jest.Mock).mockReturnValueOnce(new Promise((res) => { resolveFetch = res; }));

    const p1 = tryRefreshToken('/api/v1', TOKENS);
    const p2 = tryRefreshToken('/api/v1', TOKENS);
    resolveFetch!({ ok: true, json: async () => ({ token: 'jwt-novo' }) });

    const [r1, r2] = await Promise.all([p1, p2]);

    expect(r1).toBe('jwt-novo');
    expect(r2).toBe('jwt-novo');
    expect(global.fetch).toHaveBeenCalledTimes(1);
  });
});
