import { useState, useEffect } from 'react';
import { setupOnlineListener, syncOfflineData, getSyncQueue } from '../services/offlineSync';
import { recipesApi, pantryApi, shoppingApi } from '../services/api';

export function useOfflineSync(showSnackbar: (msg: string, type: 'success' | 'error' | 'info' | 'warning') => void) {
  const [isOnline, setIsOnline] = useState(navigator.onLine);
  const [showReconnected, setShowReconnected] = useState(false);

  useEffect(() => {
    let reconnectedTimer: ReturnType<typeof setTimeout> | null = null;

    setupOnlineListener(async () => {
      setIsOnline(true);
      setShowReconnected(true);
      if (reconnectedTimer) clearTimeout(reconnectedTimer);
      reconnectedTimer = setTimeout(() => setShowReconnected(false), 3000);
      showSnackbar('Sinal de rede recuperado! Sincronizando dados offline...', 'info');
      try {
        const success = await syncOfflineData({
          createRecipe: recipesApi.create,
          updateRecipe: recipesApi.update,
          deleteRecipe: recipesApi.delete,
          createPantryItem: pantryApi.create,
          updatePantryItem: pantryApi.update,
          deletePantryItem: pantryApi.delete,
          createShoppingItem: shoppingApi.create,
          updateShoppingItem: shoppingApi.update,
          deleteShoppingItem: shoppingApi.delete
        });
        if (success) {
          showSnackbar('Sincronização offline concluída com sucesso!', 'success');
          window.dispatchEvent(new Event('pantry-sync-updated'));
          window.dispatchEvent(new Event('recipes-sync-updated'));
        }
      } catch (err) {
        console.error('Falha ao sincronizar dados offline:', err);
      }
    });

    const handleManualSync = async () => {
      if (!navigator.onLine) {
        showSnackbar('Sem conexão com a internet.', 'error');
        return;
      }
      showSnackbar('Sincronizando com o servidor...', 'info');
      try {
        const queue = await getSyncQueue();
        if (queue.length === 0) {
          showSnackbar('Não há alterações pendentes para sincronizar.', 'info');
          return;
        }

        const success = await syncOfflineData({
          createRecipe: recipesApi.create,
          updateRecipe: recipesApi.update,
          deleteRecipe: recipesApi.delete,
          createPantryItem: pantryApi.create,
          updatePantryItem: pantryApi.update,
          deletePantryItem: pantryApi.delete,
          createShoppingItem: shoppingApi.create,
          updateShoppingItem: shoppingApi.update,
          deleteShoppingItem: shoppingApi.delete
        }, true);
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

    const handleOffline = () => {
      setIsOnline(false);
      setShowReconnected(false);
    };
    window.addEventListener('offline', handleOffline);

    return () => {
      window.removeEventListener('trigger-manual-sync', handleManualSync);
      window.removeEventListener('offline', handleOffline);
      if (reconnectedTimer) clearTimeout(reconnectedTimer);
    };
  }, [showSnackbar]);

  return { isOnline, setIsOnline, showReconnected };
}
