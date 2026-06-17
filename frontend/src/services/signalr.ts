import { HubConnectionBuilder, HubConnection, HttpTransportType } from '@microsoft/signalr';

let connection: HubConnection | null = null;

import { getApiBase } from './api';


export function startSyncConnection(familyId: string, onUpdate: (type: 'pantry' | 'shopping') => void) {
  if (connection) {
    connection.stop();
  }

  const apiBase = getApiBase();
  // Constrói a URL correta do hub com base no endpoint da API
  const baseHost = apiBase.replace('/api/v1', '');
  const hubUrl = `${baseHost}/api/sync-hub`;

  // Usa accessTokenFactory para enviar o JWT via header Authorization no handshake WebSocket,
  // evitando que o token fique exposto como query string em logs de proxy/servidor.
  connection = new HubConnectionBuilder()
    .withUrl(hubUrl, {
      accessTokenFactory: () => localStorage.getItem('jwtToken') ?? '',
      skipNegotiation: true,
      transport: HttpTransportType.WebSockets
    })
    .withAutomaticReconnect()
    .build();

  connection.on('PantryUpdated', () => {
    console.log('🔔 Atualização da Dispensa recebida via SignalR!');
    onUpdate('pantry');
  });

  connection.on('ShoppingUpdated', () => {
    console.log('🔔 Atualização da Lista de Compras recebida via SignalR!');
    onUpdate('shopping');
  });

  connection.on('UserPresenceUpdated', (userId: string, userName: string, isShoppingPage: boolean) => {
    window.dispatchEvent(new CustomEvent('signalr-user-presence', {
      detail: { userId, userName, isShoppingPage }
    }));
  });

  connection.start()
    .then(() => {
      console.log('📶 Conectado ao SignalR com sucesso!');
      connection?.invoke('JoinFamilyGroup', familyId)
        .catch(err => console.error('Erro ao entrar no grupo familiar no hub:', err));
    })
    .catch(err => {
      console.error('Erro ao conectar ao SignalR:', err);
    });

  return () => {
    if (connection) {
      connection.invoke('LeaveFamilyGroup', familyId).catch(() => {});
      connection.stop();
      connection = null;
    }
  };
}

export function sendPresenceNotification(familyId: string, userId: string, userName: string, isShoppingPage: boolean) {
  if (connection && connection.state === 'Connected') {
    connection.invoke('NotifyPresence', familyId, userId, userName, isShoppingPage)
      .catch(err => console.error('Erro ao enviar presença via SignalR:', err));
  }
}
