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
  userAgent?: string;
  deviceDetails?: string;
}

// R22-F7: a fila de logs offline só fazia push. Um período longo sem rede fazia ela crescer sem
// teto até estourar a cota do localStorage — que é onde o jwtToken também mora, então o efeito
// colateral era derrubar a sessão. Mantém os mais RECENTES.
const MAX_OFFLINE_LOGS = 50;

/**
 * R22-F1: o header Authorization não era enviado (fetch cru), e `/logs/client` herdava o
 * [Authorize] do BaseApiController → 401 em toda chamada. Como 401 RESOLVE o fetch em vez de
 * lançar, o catch nunca rodava e o log sumia em silêncio. O endpoint agora é anônimo de
 * propósito (crash na tela de login não tem sessão), e o token, quando existe, atribui o log
 * ao usuário.
 */
function buildLogHeaders(): Record<string, string> {
  const headers: Record<string, string> = {
    'Content-Type': 'application/json',
    'ngrok-skip-browser-warning': 'true'
  };
  try {
    const token = localStorage.getItem('jwtToken');
    if (token) headers['Authorization'] = `Bearer ${token}`;
  } catch { /* localStorage indisponível (modo privado): segue anônimo */ }
  return headers;
}

function queueOfflineLog(log: ClientLog) {
  try {
    const stored = localStorage.getItem('offline_logs');
    const logs: ClientLog[] = stored ? JSON.parse(stored) : [];
    logs.push(log);
    localStorage.setItem('offline_logs', JSON.stringify(logs.slice(-MAX_OFFLINE_LOGS)));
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

    const headers = buildLogHeaders();
    for (const log of logs) {
      try {
        const res = await fetch(`${apiBase}/logs/client`, {
          method: 'POST',
          headers,
          body: JSON.stringify(log)
        });
        // Erro de servidor (5xx) é transitório → mantém para a próxima. 4xx é permanente
        // (payload inválido): descarta, senão a fila nunca esvazia.
        if (res.status >= 500) failed.push(log);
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
    const res = await fetch(`${apiBase}/logs/client`, {
      method: 'POST',
      headers: buildLogHeaders(),
      body: JSON.stringify(log)
    });
    // R22-F1: um fetch que RESOLVE com status de erro não cai no catch. Antes isso fazia todo
    // log rejeitado desaparecer sem deixar rastro; agora um 5xx vai para a fila offline.
    if (res.status >= 500) queueOfflineLog(log);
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
    // R22-S14: userEmail era anexado a TODO log de erro e ia parar em texto plano na tabela de
    // logs lida pelo painel admin. O userId basta para correlacionar sem espalhar PII.
    let userId = "";
    try {
      const u = localStorage.getItem("currentUser");
      if (u) userId = JSON.parse(u).id || "";
    } catch { /* ignore error */ }

    const log: ClientLog = {
      level: 'Error',
      source,
      message: event.message || 'Erro Javascript não capturado',
      stackTrace: event.error ? event.error.stack : `${event.filename}:${event.lineno}:${event.colno}`,
      userId,
      userAgent: navigator.userAgent,
      deviceDetails
    };

    sendLog(log);
  });

  // 2. Unhandled Promise Rejections (e.g. API failures)
  window.addEventListener('unhandledrejection', (event) => {
    // R22-S14: userEmail era anexado a TODO log de erro e ia parar em texto plano na tabela de
    // logs lida pelo painel admin. O userId basta para correlacionar sem espalhar PII.
    let userId = "";
    try {
      const u = localStorage.getItem("currentUser");
      if (u) userId = JSON.parse(u).id || "";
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
