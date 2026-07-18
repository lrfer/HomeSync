import { HubConnectionBuilder, HubConnection, HttpTransportType, LogLevel } from '@microsoft/signalr';
import { getApiBase } from './api';
import { tryRefreshToken } from './api/authRefresh';
import { ShoppingChangeNotification } from '../types';

let connection: HubConnection | null = null;

// R20-F6: decodifica o `exp` do JWT (segundos epoch). Margem de 15s evita usar um token que
// expira durante o handshake. Qualquer erro de parse → tratado como expirado (força refresh).
function isJwtExpired(token: string): boolean {
  try {
    const payload = JSON.parse(atob(token.split('.')[1]));
    if (!payload.exp) return false;
    return Date.now() >= payload.exp * 1000 - 15_000;
  } catch {
    return true;
  }
}

export function startSyncConnection(familyId: string, onUpdate: (type: 'pantry' | 'shopping') => void) {
  // Captura a conexão anterior antes de substituir, para dar stop depois do start da nova
  const prevConnection = connection;
  connection = null;

  const apiBase = getApiBase();
  const baseHost = apiBase.replace('/api/v1', '');
  const hubUrl = `${baseHost}/api/sync-hub`;

  const newConnection = new HubConnectionBuilder()
    .withUrl(hubUrl, {
      // R20-F6: na reconexão automática o handshake reusa o factory — se o JWT expirou nesse meio
      // tempo, o WS levava 401 e o reconnect desistia (realtime morto até remontar). Agora renova.
      accessTokenFactory: async () => {
        const token = localStorage.getItem('jwtToken') ?? '';
        if (token && isJwtExpired(token)) {
          const refreshed = await tryRefreshToken(getApiBase(), { jwtKey: 'jwtToken', refreshKey: 'refreshToken' });
          if (refreshed) return refreshed;
        }
        return token;
      },
      skipNegotiation: true,
      transport: HttpTransportType.WebSockets
    })
    .withAutomaticReconnect()
    .configureLogging(LogLevel.None)
    .build();

  connection = newConnection;

  newConnection.on('PantryUpdated', () => { onUpdate('pantry'); });
  // O payload é opcional: instâncias antigas do backend mandavam o evento seco. Ele carrega
  // quem mexeu e o quê — é o que permite ao modo compras marcar como "fantasma" (D8) o item que
  // outro comprador acabou de finalizar, em vez de fazê-lo sumir da tela sem explicação.
  newConnection.on('ShoppingUpdated', (change?: ShoppingChangeNotification) => {
    if (change) {
      window.dispatchEvent(new CustomEvent('signalr-shopping-change', { detail: change }));
    }
    onUpdate('shopping');
  });
  newConnection.on('UserPresenceUpdated', (userId: string, userName: string, isShoppingPage: boolean) => {
    window.dispatchEvent(new CustomEvent('signalr-user-presence', {
      detail: { userId, userName, isShoppingPage }
    }));
  });

  // R20-F3: a associação a grupo é escopada por ConnectionId, que MUDA a cada reconexão.
  // Sem re-invocar JoinFamilyGroup no onreconnected, o cliente reconecta fora do grupo e
  // para de receber PantryUpdated/ShoppingUpdated silenciosamente.
  newConnection.onreconnected(() => {
    if (connection === newConnection) {
      newConnection.invoke('JoinFamilyGroup', familyId).catch(() => {});
    }
  });

  // Para a conexão anterior (await) antes de iniciar a nova, evitando race condition
  const stopThenStart = async () => {
    if (prevConnection) {
      try { await prevConnection.stop(); } catch { /* ignore */ }
    }
    // Se foi substituída novamente durante o stop, abandona
    if (connection !== newConnection) return;
    try {
      await newConnection.start();
      if (connection !== newConnection) return;
      await newConnection.invoke('JoinFamilyGroup', familyId);
    } catch (err) {
      if (connection === newConnection) {
        console.error('Erro ao conectar ao SignalR:', err);
      }
    }
  };

  stopThenStart();

  return () => {
    if (connection === newConnection) connection = null;
    newConnection.invoke('LeaveFamilyGroup', familyId).catch(() => {});
    newConnection.stop().catch(() => {});
  };
}

export function sendPresenceNotification(familyId: string, userId: string, userName: string, isShoppingPage: boolean) {
  if (connection && connection.state === 'Connected') {
    connection.invoke('NotifyPresence', familyId, userId, userName, isShoppingPage)
      .catch(err => console.error('Erro ao enviar presença via SignalR:', err));
  }
}
