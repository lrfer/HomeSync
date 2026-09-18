// Login com Google na web (Google Identity Services). O script oficial é carregado sob demanda,
// só na tela de login, como <script src> externo — nunca inline (a CSP é `script-src 'self'` +
// a origem do Google liberada no nginx.conf).

declare global {
  // Injetado pelo `define` do vite.config.ts (VITE_GOOGLE_CLIENT_ID). Mesmo motivo do
  // __HOMESYNC_API_BASE__: o ts-jest não suporta `import.meta`.
  var __HOMESYNC_GOOGLE_CLIENT_ID__: string | undefined;

  interface Window {
    google?: {
      accounts: {
        id: {
          initialize: (config: {
            client_id: string;
            callback: (response: { credential?: string }) => void;
            ux_mode?: 'popup' | 'redirect';
            auto_select?: boolean;
            cancel_on_tap_outside?: boolean;
          }) => void;
          renderButton: (parent: HTMLElement, options: Record<string, unknown>) => void;
          disableAutoSelect: () => void;
        };
      };
    };
  }
}

export const GIS_SCRIPT_SRC = 'https://accounts.google.com/gsi/client';

/** Client ID Web do Google, ou vazio quando o login com Google não está configurado. */
export function getGoogleClientId(): string {
  return (globalThis.__HOMESYNC_GOOGLE_CLIENT_ID__ || '').trim();
}

let loading: Promise<void> | null = null;

/** Carrega o script do Google uma vez só; chamadas seguintes reaproveitam a mesma promessa. */
export function loadGoogleIdentity(): Promise<void> {
  if (typeof window !== 'undefined' && window.google?.accounts?.id) return Promise.resolve();
  if (loading) return loading;

  loading = new Promise<void>((resolve, reject) => {
    const script = document.createElement('script');
    script.src = GIS_SCRIPT_SRC;
    script.async = true;
    script.defer = true;
    script.onload = () => resolve();
    script.onerror = () => {
      loading = null; // permite tentar de novo (ex.: rede voltou)
      script.remove();
      reject(new Error('google-identity-load-failed'));
    };
    document.head.appendChild(script);
  });
  return loading;
}

/** Só para testes: esquece o carregamento anterior. */
export function __resetGoogleIdentityForTests(): void {
  loading = null;
}
