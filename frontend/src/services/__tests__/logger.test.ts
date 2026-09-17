jest.mock('../api', () => ({
  getApiBase: jest.fn(() => '/api/v1'),
}));

jest.mock('../../utils/platform', () => ({
  isCapacitor: jest.fn(() => false),
}));

import { sendLog, syncOfflineLogs, setupGlobalErrorHandlers, ClientLog } from '../logger';

const mockLog: ClientLog = {
  level: 'Error',
  source: 'Frontend-Web',
  message: 'Mensagem de teste',
};

describe('sendLog', () => {
  it('faz POST para /api/v1/logs/client com o log serializado', async () => {
    (global.fetch as jest.Mock).mockResolvedValueOnce({ ok: true });

    await sendLog(mockLog);

    expect(global.fetch).toHaveBeenCalledWith(
      '/api/v1/logs/client',
      expect.objectContaining({
        method: 'POST',
        headers: expect.objectContaining({ 'Content-Type': 'application/json' }),
        body: JSON.stringify(mockLog),
      })
    );
  });

  it('enfileira log em localStorage quando fetch falha', async () => {
    (global.fetch as jest.Mock).mockRejectedValueOnce(new Error('Network error'));
    (localStorage.getItem as jest.Mock).mockReturnValueOnce(null);

    await sendLog(mockLog);

    expect(localStorage.setItem).toHaveBeenCalledWith(
      'offline_logs',
      JSON.stringify([mockLog])
    );
  });

  it('adiciona ao array existente ao enfileirar', async () => {
    const existing: ClientLog[] = [{ level: 'Warning', source: 'Frontend-Web', message: 'Anterior' }];
    (global.fetch as jest.Mock).mockRejectedValueOnce(new Error('Network error'));
    // R22-F1: o envio passou a ler também o jwtToken (para atribuir o log ao usuário), então
    // mockReturnValueOnce seria consumido pela chamada errada. Mock por CHAVE é à prova disso.
    (localStorage.getItem as jest.Mock).mockImplementation((key: string) =>
      key === 'offline_logs' ? JSON.stringify(existing) : null
    );

    await sendLog(mockLog);

    expect(localStorage.setItem).toHaveBeenCalledWith(
      'offline_logs',
      JSON.stringify([...existing, mockLog])
    );
  });

  it('envia log com todos os campos opcionais', async () => {
    (global.fetch as jest.Mock).mockResolvedValueOnce({ ok: true });
    const fullLog: ClientLog = {
      level: 'Fatal',
      source: 'Frontend-Mobile',
      message: 'Crash',
      stackTrace: 'at foo.ts:10',
      requestPath: '/pantry',
      requestMethod: 'POST',
      userId: 'user_123',
      userEmail: 'test@test.com',
      userAgent: 'Mozilla/5.0',
      deviceDetails: 'Android 14',
    };

    await sendLog(fullLog);

    expect(global.fetch).toHaveBeenCalledWith(
      '/api/v1/logs/client',
      expect.objectContaining({ body: JSON.stringify(fullLog) })
    );
  });
});

describe('syncOfflineLogs', () => {
  it('não faz nada quando offline_logs é null', async () => {
    (localStorage.getItem as jest.Mock).mockReturnValueOnce(null);

    await syncOfflineLogs();

    expect(global.fetch).not.toHaveBeenCalled();
  });

  it('não faz nada quando offline_logs é array vazio', async () => {
    (localStorage.getItem as jest.Mock).mockReturnValueOnce('[]');

    await syncOfflineLogs();

    expect(global.fetch).not.toHaveBeenCalled();
  });

  it('envia logs armazenados e remove do localStorage', async () => {
    const stored: ClientLog[] = [
      { level: 'Warning', source: 'Frontend-Web', message: 'Log offline' },
    ];
    (localStorage.getItem as jest.Mock).mockReturnValueOnce(JSON.stringify(stored));
    (global.fetch as jest.Mock).mockResolvedValueOnce({ ok: true });

    await syncOfflineLogs();

    expect(localStorage.removeItem).toHaveBeenCalledWith('offline_logs');
    expect(global.fetch).toHaveBeenCalledTimes(1);
    expect(global.fetch).toHaveBeenCalledWith(
      '/api/v1/logs/client',
      expect.objectContaining({ method: 'POST', body: JSON.stringify(stored[0]) })
    );
  });

  it('re-enfileira log quando reenvio falha', async () => {
    const stored: ClientLog[] = [{ level: 'Error', source: 'Frontend-Web', message: 'Erro offline' }];
    // Uma única leitura: syncOfflineLogs re-grava os que falharam com setItem direto, sem
    // passar por queueOfflineLog. O segundo mockReturnValueOnce(null) que havia aqui nunca era
    // consumido e "vazava" para o teste seguinte (que lia null e não enviava nada).
    (localStorage.getItem as jest.Mock).mockReturnValueOnce(JSON.stringify(stored));
    (global.fetch as jest.Mock).mockRejectedValueOnce(new Error('Network error'));

    await syncOfflineLogs();

    expect(localStorage.setItem).toHaveBeenCalledWith(
      'offline_logs',
      JSON.stringify(stored)
    );
  });

  it('envia múltiplos logs em sequência', async () => {
    const stored: ClientLog[] = [
      { level: 'Info', source: 'Frontend-Web', message: 'Log 1' },
      { level: 'Warning', source: 'Frontend-Web', message: 'Log 2' },
    ];
    (localStorage.getItem as jest.Mock).mockReturnValueOnce(JSON.stringify(stored));
    (global.fetch as jest.Mock)
      .mockResolvedValueOnce({ ok: true })
      .mockResolvedValueOnce({ ok: true });

    await syncOfflineLogs();

    expect(global.fetch).toHaveBeenCalledTimes(2);
  });
});

describe('setupGlobalErrorHandlers — registro de listeners', () => {
  it('registra listeners de error, unhandledrejection e online', () => {
    const spy = jest.spyOn(window, 'addEventListener');

    setupGlobalErrorHandlers();

    const eventTypes = spy.mock.calls.map(([type]) => type);
    expect(eventTypes).toContain('error');
    expect(eventTypes).toContain('unhandledrejection');
    expect(eventTypes).toContain('online');

    spy.mockRestore();
  });
});

describe('setupGlobalErrorHandlers — callbacks dos eventos', () => {
  beforeAll(() => {
    jest.useFakeTimers();
    setupGlobalErrorHandlers();
  });

  afterAll(() => {
    jest.useRealTimers();
  });

  it('error listener chama sendLog ao disparar window error', () => {
    (global.fetch as jest.Mock).mockResolvedValue({ ok: true });

    window.dispatchEvent(
      new ErrorEvent('error', { message: 'JS error capturado', error: new Error('test') })
    );

    expect(global.fetch).toHaveBeenCalledWith(
      '/api/v1/logs/client',
      expect.objectContaining({ method: 'POST' })
    );
    const body = JSON.parse((global.fetch as jest.Mock).mock.calls[0][1].body);
    expect(body.level).toBe('Error');
    expect(body.message).toBe('JS error capturado');
  });

  it('error listener usa stackTrace do error.stack quando disponível', () => {
    (global.fetch as jest.Mock).mockResolvedValue({ ok: true });
    const err = new Error('Com stack');

    window.dispatchEvent(new ErrorEvent('error', { message: 'Com stack', error: err }));

    const body = JSON.parse((global.fetch as jest.Mock).mock.calls[0][1].body);
    expect(body.stackTrace).toBe(err.stack);
  });

  it('error listener usa filename:line:col quando error está ausente', () => {
    (global.fetch as jest.Mock).mockResolvedValue({ ok: true });

    window.dispatchEvent(
      new ErrorEvent('error', { message: 'Sem error obj', filename: 'foo.js', lineno: 5, colno: 10 })
    );

    const body = JSON.parse((global.fetch as jest.Mock).mock.calls[0][1].body);
    expect(body.stackTrace).toBe('foo.js:5:10');
  });

  /**
   * R22-S14: o log carregava o e-mail do usuário em TODO erro e ele ia parar em texto plano na
   * tabela de logs lida pelo painel admin. O userId basta para correlacionar. O teste agora
   * garante que o e-mail NÃO vai junto.
   */
  it('error listener envia userId mas NÃO envia o e-mail do usuário', () => {
    (global.fetch as jest.Mock).mockResolvedValue({ ok: true });
    const user = { id: 'u42', email: 'user@test.com' };
    (localStorage.getItem as jest.Mock).mockImplementation((key: string) => {
      if (key === 'currentUser') return JSON.stringify(user);
      return null;
    });

    window.dispatchEvent(new ErrorEvent('error', { message: 'Error com user' }));

    const body = JSON.parse((global.fetch as jest.Mock).mock.calls[0][1].body);
    expect(body.userId).toBe('u42');
    expect(body.userEmail).toBeUndefined();
  });

  /**
   * R22-F1: o header Authorization não era enviado e o endpoint exigia auth → 401 em toda
   * chamada, e como 401 RESOLVE o fetch, o log sumia sem deixar rastro.
   */
  it('envia o Authorization quando há sessão', () => {
    (global.fetch as jest.Mock).mockResolvedValue({ ok: true });
    (localStorage.getItem as jest.Mock).mockImplementation((key: string) =>
      key === 'jwtToken' ? 'token-abc' : null
    );

    window.dispatchEvent(new ErrorEvent('error', { message: 'Erro qualquer' }));

    const headers = (global.fetch as jest.Mock).mock.calls[0][1].headers;
    expect(headers['Authorization']).toBe('Bearer token-abc');
  });

  it('unhandledrejection listener envia log com mensagem da rejeição (Error)', () => {
    (global.fetch as jest.Mock).mockResolvedValue({ ok: true });

    const event = Object.assign(new Event('unhandledrejection'), {
      reason: new Error('Promise rejeitada'),
      promise: Promise.resolve(),
    });
    window.dispatchEvent(event);

    expect(global.fetch).toHaveBeenCalled();
    const body = JSON.parse((global.fetch as jest.Mock).mock.calls[0][1].body);
    expect(body.message).toContain('Promise rejeitada');
    expect(body.level).toBe('Error');
  });

  it('unhandledrejection listener envia log com string da rejeição (não-Error)', () => {
    (global.fetch as jest.Mock).mockResolvedValue({ ok: true });

    const event = Object.assign(new Event('unhandledrejection'), {
      reason: 'string de erro simples',
      promise: Promise.resolve(),
    });
    window.dispatchEvent(event);

    const body = JSON.parse((global.fetch as jest.Mock).mock.calls[0][1].body);
    expect(body.message).toContain('string de erro simples');
  });

  it('online listener chama syncOfflineLogs (retorna cedo quando não há logs)', () => {
    (localStorage.getItem as jest.Mock).mockReturnValue(null);

    window.dispatchEvent(new Event('online'));

    expect(global.fetch).not.toHaveBeenCalled();
  });

  it('setTimeout inicial dispara syncOfflineLogs após 3000ms', () => {
    (localStorage.getItem as jest.Mock).mockReturnValue(null);

    jest.advanceTimersByTime(3000);

    expect(global.fetch).not.toHaveBeenCalled(); // sem logs enfileirados
  });
});
