import { LocalNotifications } from '@capacitor/local-notifications';
import { pantryApi } from './api';

const LAST_CHECK_KEY = 'pantryNotifLastCheck';
/** Intervalo mínimo entre verificações: 6 horas */
const MIN_INTERVAL_MS = 6 * 60 * 60 * 1000;
const CHANNEL_ID = 'pantry_expiry';
const NOTIF_ID = 2001;

const isNative = (): boolean =>
  !!(window as any).Capacitor && (window as any).Capacitor.getPlatform() !== 'web';

async function ensureChannel(): Promise<void> {
  if (!isNative()) return;
  try {
    await LocalNotifications.createChannel({
      id: CHANNEL_ID,
      name: 'Vencimento de Dispensa',
      description: 'Avisa quando itens da dispensa estão próximos do vencimento',
      importance: 4, // HIGH
      vibration: true,
      sound: 'default',
    });
  } catch {
    // Canal já existe ou plataforma não suporta — ignorar
  }
}

/**
 * Verifica itens prestes a vencer e emite notificação local (Android) ou
 * Web Notification API (browser). Throttled para no máximo 1 vez a cada 6h.
 * Silencioso em erros (não impede o app de carregar).
 */
export async function checkPantryExpiryNotifications(days = 3): Promise<void> {
  // Só executa quando há sessão ativa
  const token = localStorage.getItem('jwtToken');
  if (!token) return;

  const lastCheck = parseInt(localStorage.getItem(LAST_CHECK_KEY) || '0', 10);
  if (Date.now() - lastCheck < MIN_INTERVAL_MS) return;

  try {
    const expiring = await pantryApi.getExpiring(days);
    if (!expiring?.length) {
      localStorage.setItem(LAST_CHECK_KEY, String(Date.now()));
      return;
    }

    const title =
      expiring.length === 1
        ? `"${expiring[0].name}" vence em breve`
        : `${expiring.length} itens na dispensa vencem em ${days} dias`;
    const body = expiring
      .slice(0, 4)
      .map((i: any) => i.name)
      .join(', ') + (expiring.length > 4 ? '...' : '');

    if (isNative()) {
      await ensureChannel();
      const perms = await LocalNotifications.checkPermissions();
      if (perms.display !== 'granted') return;

      await LocalNotifications.schedule({
        notifications: [
          {
            id: NOTIF_ID,
            title: 'HomeSync — Dispensa',
            body: `${title}. ${body}`,
            channelId: CHANNEL_ID,
            schedule: { at: new Date(Date.now() + 500) },
            smallIcon: 'ic_stat_notification',
            iconColor: '#f97316',
          },
        ],
      });
    } else if ('Notification' in window) {
      if (Notification.permission === 'denied') return;

      if (Notification.permission !== 'granted') {
        const result = await Notification.requestPermission();
        if (result !== 'granted') return;
      }

      new Notification('HomeSync — Dispensa', {
        body: `${title}.\n${body}`,
        icon: '/icons/icon-192.png',
        tag: 'pantry-expiry', // substitui notificação anterior do mesmo tipo
      });
    }

    localStorage.setItem(LAST_CHECK_KEY, String(Date.now()));
  } catch (err) {
    console.error('[PantryNotif] Erro ao verificar vencimentos:', err);
  }
}

/** Reseta o throttle (útil após o usuário entrar na tela de Dispensa). */
export function resetPantryNotifThrottle(): void {
  localStorage.removeItem(LAST_CHECK_KEY);
}
