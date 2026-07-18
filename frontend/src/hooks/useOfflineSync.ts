import { useState, useEffect } from 'react';
import { setupOnlineListener, syncOfflineData, getSyncQueue } from '../services/offlineSync';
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
  deleteShoppingItem: shoppingApi.delete
};

export function useOfflineSync(showSnackbar: (msg: string, type: 'success' | 'error' | 'info' | 'warning') => void) {
  const [isOnline, setIsOnline] = useState(navigator.onLine);

  useEffect(() => {
    // Reconexão é silenciosa: sincroniza em segundo plano e o status fica só na bolinha do header.
    const removeOnlineListener = setupOnlineListener(async () => {
      setIsOnline(true);
      try {
        // R20-F7: só recarregar as telas se havia mesmo alterações pendentes — sem fila, a
        // reconexão disparava 3 GETs completos (incluindo getAll de receitas) à toa.
        const hadPending = (await getSyncQueue()).length > 0;
        const success = await syncOfflineData(syncCallbacks);
        if (success && hadPending) {
          window.dispatchEvent(new Event('pantry-sync-updated'));
          window.dispatchEvent(new Event('recipes-sync-updated'));
          window.dispatchEvent(new Event('shopping-sync-updated'));
        }
      } catch (err) {
        console.error('Falha ao sincronizar dados offline:', err);
      }
    });

    // Fila pendente de uma sessão ANTERIOR: o listener acima só dispara na TRANSIÇÃO
    // offline→online. Um app que abre já online nunca drenava, então itens criados offline
    // ficavam presos com id `temp_` e qualquer edição sobre eles ia parar no servidor (400).
    let cancelled = false;
    (async () => {
      if (!navigator.onLine) return;
      try {
        if ((await getSyncQueue()).length === 0) return;
        const success = await syncOfflineData(syncCallbacks);
        if (success && !cancelled) {
          window.dispatchEvent(new Event('pantry-sync-updated'));
          window.dispatchEvent(new Event('recipes-sync-updated'));
          window.dispatchEvent(new Event('shopping-sync-updated'));
        }
      } catch (err) {
        console.error('Falha ao drenar a fila offline pendente na abertura:', err);
      }
    })();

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
        const queue = await getSyncQueue();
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
    };
  }, [showSnackbar]);

  return { isOnline, setIsOnline };
}
