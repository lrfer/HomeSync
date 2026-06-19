import { HubConnectionBuilder, HubConnection, HttpTransportType, LogLevel } from '@microsoft/signalr';
import { getApiBase } from './api';

let connection: HubConnection | null = null;

export function startSyncConnection(familyId: string, onUpdate: (type: 'pantry' | 'shopping') => void) {
  // Captura a conexão anterior antes de substituir, para dar stop depois do start da nova
  const prevConnection = connection;
  connection = null;

  const apiBase = getApiBase();
  const baseHost = apiBase.replace('/api/v1', '');
  const hubUrl = `${baseHost}/api/sync-hub`;

  const newConnection = new HubConnectionBuilder()
    .withUrl(hubUrl, {
      accessTokenFactory: () => localStorage.getItem('jwtToken') ?? '',
      skipNegotiation: true,
      transport: HttpTransportType.WebSockets
    })
    .withAutomaticReconnect()
    .configureLogging(LogLevel.None)
    .build();

  connection = newConnection;

  newConnection.on('PantryUpdated', () => { onUpdate('pantry'); });
  newConnection.on('ShoppingUpdated', () => { onUpdate('shopping'); });
  newConnection.on('UserPresenceUpdated', (userId: string, userName: string, isShoppingPage: boolean) => {
    window.dispatchEvent(new CustomEvent('signalr-user-presence', {
      detail: { userId, userName, isShoppingPage }
    }));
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
