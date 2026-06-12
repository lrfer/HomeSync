function getApiBase(): string {
  const isCapacitor = !!(window as any).Capacitor || 
                      window.location.protocol === 'capacitor:' || 
                      window.location.protocol === 'http-localhost:' ||
                      (window.location.hostname === 'localhost' && window.location.port === '');

  if (isCapacitor) {
    return 'https://ea52-177-191-116-116.ngrok-free.app/api';
  }
  if (import.meta.env.PROD) {
    return '/api';
  }
  return 'http://localhost:5000/api';
}

export interface ClientLog {
  level: 'Info' | 'Warning' | 'Error' | 'Fatal';
  source: string;
  message: string;
  stackTrace?: string;
  requestPath?: string;
  requestMethod?: string;
  userId?: string;
  userEmail?: string;
  userAgent?: string;
  deviceDetails?: string;
}

export async function sendLog(log: ClientLog) {
  try {
    const apiBase = getApiBase();
    await fetch(`${apiBase}/logs/client`, {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
        'ngrok-skip-browser-warning': 'true'
      },
      body: JSON.stringify(log)
    });
  } catch (err) {
    console.error('Falha ao transmitir log de erro para o servidor:', err);
  }
}

export function setupGlobalErrorHandlers() {
  const isCapacitor = !!(window as any).Capacitor || 
                      window.location.protocol === 'capacitor:' || 
                      window.location.protocol === 'http-localhost:';

  const source = isCapacitor ? 'Frontend-Mobile' : 'Frontend-Web';
  const deviceDetails = `Viewport: ${window.innerWidth}x${window.innerHeight}, Platform: ${navigator.platform}`;

  // 1. Uncaught Javascript Exceptions
  window.addEventListener('error', (event) => {
    let userId = '';
    let userEmail = '';
    try {
      const u = localStorage.getItem('currentUser');
      if (u) {
        const user = JSON.parse(u);
        userId = user.id || '';
        userEmail = user.email || '';
      }
    } catch {}

    const log: ClientLog = {
      level: 'Error',
      source,
      message: event.message || 'Erro Javascript não capturado',
      stackTrace: event.error ? event.error.stack : `${event.filename}:${event.lineno}:${event.colno}`,
      userId,
      userEmail,
      userAgent: navigator.userAgent,
      deviceDetails
    };

    sendLog(log);
  });

  // 2. Unhandled Promise Rejections (e.g. API failures)
  window.addEventListener('unhandledrejection', (event) => {
    let userId = '';
    let userEmail = '';
    try {
      const u = localStorage.getItem('currentUser');
      if (u) {
        const user = JSON.parse(u);
        userId = user.id || '';
        userEmail = user.email || '';
      }
    } catch {}

    const reason = event.reason;
    const message = reason instanceof Error ? reason.message : String(reason);
    const stackTrace = reason instanceof Error ? reason.stack : undefined;

    const log: ClientLog = {
      level: 'Error',
      source,
      message: `Promessa Rejeitada: ${message}`,
      stackTrace,
      userId,
      userEmail,
      userAgent: navigator.userAgent,
      deviceDetails
    };

    sendLog(log);
  });
}
