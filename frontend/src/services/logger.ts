import { getApiBase } from './api';
import { isCapacitor } from '../utils/platform';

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

function queueOfflineLog(log: ClientLog) {
  try {
    const stored = localStorage.getItem('offline_logs');
    const logs: ClientLog[] = stored ? JSON.parse(stored) : [];
    logs.push(log);
    localStorage.setItem('offline_logs', JSON.stringify(logs));
  } catch (err) {
    console.error('Erro ao enfileirar log offline:', err);
  }
}

export async function syncOfflineLogs() {
  if (!navigator.onLine) return;
  try {
    const stored = localStorage.getItem('offline_logs');
    if (!stored) return;
    const logs: ClientLog[] = JSON.parse(stored);
    if (logs.length === 0) return;

    const apiBase = getApiBase();
    const failed: ClientLog[] = [];

    for (const log of logs) {
      try {
        await fetch(`${apiBase}/logs/client`, {
          method: 'POST',
          headers: {
            'Content-Type': 'application/json',
            'ngrok-skip-browser-warning': 'true'
          },
          body: JSON.stringify(log)
        });
      } catch (err) {
        console.error('Falha ao reenviar log offline:', err);
        failed.push(log);
      }
    }

    // Só remove/atualiza o localStorage DEPOIS de tentar enviar todos —
    // assim logs não enviados sobrevivem a crashs parciais.
    if (failed.length > 0) {
      localStorage.setItem('offline_logs', JSON.stringify(failed));
    } else {
      localStorage.removeItem('offline_logs');
    }
  } catch (err) {
    console.error('Erro ao sincronizar logs offline:', err);
  }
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
    queueOfflineLog(log);
  }
}

export function setupGlobalErrorHandlers() {
  const isCapacitorApp = isCapacitor() ||
                      window.location.protocol === 'capacitor:' ||
                      window.location.protocol === 'http-localhost:';

  const source = isCapacitorApp ? 'Frontend-Mobile' : 'Frontend-Web';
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
    } catch { /* ignore error */ }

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
    } catch { /* ignore error */ }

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

  // 3. Online event connection restoration trigger
  window.addEventListener('online', () => {
    syncOfflineLogs();
  });

  // Trigger sync on setup
  setTimeout(() => {
    syncOfflineLogs();
  }, 3000);
}
