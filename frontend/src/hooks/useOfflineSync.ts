import { useState, useEffect } from 'react';
import { setupOnlineListener, syncOfflineData, getOwnSyncQueue } from '../services/offlineSync';
import { recipesApi, pantryApi, shoppingApi } from '../services/api';

const syncCallbacks = {
  createRecipe: recipesApi.create,
  updateRecipe: recipesApi.update,
  deleteRecipe: recipesApi.delete,
  createPantryItem: pantryApi.create,
  updatePantryItem: pantryApi.update,
  deletePantryItem: pantryApi.delete,
  createShoppingItem: shoppingApi.create,
  updateShoppingItem: shoppingApi.update,
  deleteShoppingItem: shoppingApi.delete,
  setShoppingItemChecked: shoppingApi.setChecked
};

export function useOfflineSync(showSnackbar: (msg: string, type: 'success' | 'error' | 'info' | 'warning') => void) {
  const [isOnline, setIsOnline] = useState(navigator.onLine);

  useEffect(() => {
    let cancelled = false;

    /**
     * Drena a fila pendente e recarrega as telas se algo foi sincronizado.
     * Chamado nos TRÊS gatilhos possíveis de "dá para sincronizar agora":
     *  1. a REDE voltou (evento `online`);
     *  2. o app ABRIU já online com fila de uma sessão anterior;
     *  3. o BACKEND voltou (heartbeat) — a rede nunca caiu, então o evento `online` não dispara.
     * Sem o (3), um item criado enquanto a API estava fora ficava preso com id `temp_`
     * indefinidamente, e editá-lo mandava esse id ao servidor (400).
     */
    const drainPendingQueue = async (context: string) => {
      if (!navigator.onLine) return;
      try {
        // R20-F7: só recarregar as telas se havia mesmo alterações pendentes — sem fila, a
        // reconexão disparava 3 GETs completos (incluindo getAll de receitas) à toa.
        if ((await getOwnSyncQueue()).length === 0) return;
        const success = await syncOfflineData(syncCallbacks);
        if (success && !cancelled) {
          window.dispatchEvent(new Event('pantry-sync-updated'));
          window.dispatchEvent(new Event('recipes-sync-updated'));
          window.dispatchEvent(new Event('shopping-sync-updated'));
        }
      } catch (err) {
        console.error(`Falha ao sincronizar dados offline (${context}):`, err);
      }
    };

    // (1) Rede voltou — silencioso: o status fica só na bolinha do header.
    const removeOnlineListener = setupOnlineListener(() => {
      setIsOnline(true);
      void drainPendingQueue('rede voltou');
    });

    // (2) App abriu já online com fila pendente de sessão anterior.
    void drainPendingQueue('abertura');

    // (3) Backend voltou (detectado pelo heartbeat) com a rede sempre de pé.
    const handleBackendRecovered = () => { void drainPendingQueue('backend voltou'); };
    window.addEventListener('backend-recovered', handleBackendRecovered);

    // (4) Alguém logou. Depois de uma sessão expirada, as alterações offline do usuário ficam
    // guardadas esperando por ele — sem este gatilho, só subiam no próximo evento de rede.
    const handleSessionStarted = () => { void drainPendingQueue('login'); };
    window.addEventListener('session-started', handleSessionStarted);

    // R20-F5: alterações offline descartadas por erro permanente (4xx) avisam o usuário —
    // antes sumiam só com um console.warn.
    const handleDiscarded = (e: Event) => {
      const count = (e as CustomEvent<{ count: number }>).detail?.count ?? 0;
      if (count > 0) {
        showSnackbar(
          count === 1
            ? 'Uma alteração feita offline não pôde ser sincronizada e foi descartada.'
            : `${count} alterações feitas offline não puderam ser sincronizadas e foram descartadas.`,
          'warning'
        );
      }
    };
    window.addEventListener('offline-actions-discarded', handleDiscarded);

    const handleManualSync = async () => {
      if (!navigator.onLine) {
        showSnackbar('Sem conexão com a internet.', 'error');
        return;
      }
      showSnackbar('Sincronizando com o servidor...', 'info');
      try {
        const queue = await getOwnSyncQueue();
        if (queue.length === 0) {
          showSnackbar('Não há alterações pendentes para sincronizar.', 'info');
          return;
        }

        const success = await syncOfflineData(syncCallbacks, true);
        if (success) {
          showSnackbar('Dados sincronizados com sucesso!', 'success');
          window.dispatchEvent(new Event('pantry-sync-updated'));
          window.dispatchEvent(new Event('recipes-sync-updated'));
          window.dispatchEvent(new Event('shopping-sync-updated'));
        } else {
          showSnackbar('Conexão instável ou falha ao sincronizar com o servidor.', 'warning');
        }
      } catch (err) {
        showSnackbar('Erro ao sincronizar dados.', 'error');
        console.error(err);
      }
    };

    window.addEventListener('trigger-manual-sync', handleManualSync);

    const handleOffline = () => setIsOnline(false);
    window.addEventListener('offline', handleOffline);

    return () => {
      cancelled = true;
      removeOnlineListener();
      window.removeEventListener('trigger-manual-sync', handleManualSync);
      window.removeEventListener('offline', handleOffline);
      window.removeEventListener('offline-actions-discarded', handleDiscarded);
      window.removeEventListener('backend-recovered', handleBackendRecovered);
      window.removeEventListener('session-started', handleSessionStarted);
    };
  }, [showSnackbar]);

  return { isOnline, setIsOnline };
}
