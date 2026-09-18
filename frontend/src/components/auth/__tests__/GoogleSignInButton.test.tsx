import { render, screen, waitFor, act } from '@testing-library/react';
import GoogleSignInButton from '../GoogleSignInButton';
import { GIS_SCRIPT_SRC, __resetGoogleIdentityForTests } from '../../../services/googleIdentity';

// Login com Google na web: o botão é o oficial do Google (renderButton) e o ID token vai direto
// para quem chamou — nada de e-mail/nome do cliente.

jest.mock('react-i18next', () => ({
  useTranslation: () => ({ t: (key: string) => key, i18n: { language: 'pt-BR' } }),
}));

const initialize = jest.fn();
const renderButton = jest.fn();

function instalarGoogleFalso() {
  window.google = { accounts: { id: { initialize, renderButton, disableAutoSelect: jest.fn() } } };
}

describe('GoogleSignInButton', () => {
  beforeEach(() => {
    jest.clearAllMocks();
    __resetGoogleIdentityForTests();
    delete window.google;
    delete (window as any).Capacitor;
    document.head.querySelectorAll('script').forEach(s => s.remove());
    globalThis.__HOMESYNC_GOOGLE_CLIENT_ID__ = 'web-client.apps.googleusercontent.com';
  });

  afterAll(() => {
    globalThis.__HOMESYNC_GOOGLE_CLIENT_ID__ = undefined;
  });

  it('sem client ID: botão desabilitado com aviso e nenhum script do Google', () => {
    globalThis.__HOMESYNC_GOOGLE_CLIENT_ID__ = '';
    render(<GoogleSignInButton onCredential={jest.fn()} />);

    expect(screen.getByRole('button', { name: 'googleBtn' })).toBeDisabled();
    expect(screen.getByText('googleNotConfigured')).toBeInTheDocument();
    expect(document.querySelector(`script[src="${GIS_SCRIPT_SRC}"]`)).toBeNull();
  });

  it('no app nativo: botão desabilitado (o GIS não roda no WebView)', () => {
    (window as any).Capacitor = { getPlatform: () => 'android' };
    render(<GoogleSignInButton onCredential={jest.fn()} />);

    expect(screen.getByRole('button', { name: 'googleBtn' })).toBeDisabled();
    expect(screen.getByText('googleNativePending')).toBeInTheDocument();
  });

  it('carrega o script externo e renderiza o botão oficial com o client ID', async () => {
    render(<GoogleSignInButton onCredential={jest.fn()} />);

    const script = document.querySelector(`script[src="${GIS_SCRIPT_SRC}"]`) as HTMLScriptElement;
    expect(script).not.toBeNull();
    instalarGoogleFalso();
    await act(async () => { script.onload?.(new Event('load')); });

    await waitFor(() => expect(renderButton).toHaveBeenCalled());
    expect(initialize).toHaveBeenCalledWith(expect.objectContaining({
      client_id: 'web-client.apps.googleusercontent.com',
      ux_mode: 'popup',
    }));
    expect(renderButton.mock.calls[0][0]).toBe(screen.getByTestId('google-signin'));
  });

  it('entrega o ID token recebido do Google para quem chamou', async () => {
    instalarGoogleFalso();
    const onCredential = jest.fn();
    render(<GoogleSignInButton onCredential={onCredential} />);
    await waitFor(() => expect(initialize).toHaveBeenCalled());

    const { callback } = initialize.mock.calls[0][0];
    callback({ credential: 'id-token-do-google' });
    callback({}); // resposta sem credencial é ignorada

    expect(onCredential).toHaveBeenCalledTimes(1);
    expect(onCredential).toHaveBeenCalledWith('id-token-do-google');
  });

  it('falha ao carregar o script: botão desabilitado com aviso de conexão', async () => {
    render(<GoogleSignInButton onCredential={jest.fn()} />);
    const script = document.querySelector(`script[src="${GIS_SCRIPT_SRC}"]`) as HTMLScriptElement;

    await act(async () => { script.onerror?.(new Event('error')); });

    expect(await screen.findByText('googleLoadErr')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'googleBtn' })).toBeDisabled();
  });
});
