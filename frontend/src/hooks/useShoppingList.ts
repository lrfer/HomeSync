import { useState, useEffect, useCallback, useRef } from 'react';
import { shoppingApi, recipesApi } from '../services/api';
import { ShoppingItem, User } from '../types';
import { isOnline, getLocalShopping, setLocalShopping } from '../services/offlineSync';
import { sendPresenceNotification } from '../services/signalr';
import { syncShoppingWidgetData } from '../services/widgetSync';

export function useShoppingList(profileId: string | null) {
  const [items, setItems] = useState<ShoppingItem[]>([]);
  const [loading, setLoading] = useState(true);
  const [allTags, setAllTags] = useState<string[]>([]);
  const [selectedListName, setSelectedListName] = useState('Geral');
  
  const [customListNames, setCustomListNames] = useState<string[]>(() => {
    try {
      const saved = localStorage.getItem('customListNames');
      return saved ? JSON.parse(saved) : [];
    } catch {
      return [];
    }
  });

  const [currentUser, setCurrentUser] = useState<User | null>(null);
  const [activeCoShoppers, setActiveCoShoppers] = useState<Record<string, { userName: string; timestamp: number }>>({});
  // R20-F8: tags de receita carregadas UMA vez — antes, cada evento realtime `ShoppingUpdated`
  // (co-shopping) refazia recipesApi.getAll() só para recalcular tags.
  const recipeTagsRef = useRef<string[]>([]);

  useEffect(() => {
    try {
      const saved = localStorage.getItem('currentUser');
      if (saved) setCurrentUser(JSON.parse(saved));
    } catch (e) {
      console.error(e);
    }
  }, []);

  useEffect(() => {
    localStorage.setItem('customListNames', JSON.stringify(customListNames));
  }, [customListNames]);

  // Co-shopping real-time presence
  useEffect(() => {
    if (!currentUser || !profileId) return;

    sendPresenceNotification(profileId, currentUser.id, currentUser.name || currentUser.email, true);
    const interval = setInterval(() => {
      sendPresenceNotification(profileId, currentUser.id, currentUser.name || currentUser.email, true);
    }, 4000);

    const handlePresence = (e: Event) => {
      const customEvent = e as CustomEvent;
      const { userId, userName, isShoppingPage } = customEvent.detail;
      if (userId === currentUser.id) return;

      setActiveCoShoppers(prev => {
        const next = { ...prev };
        if (isShoppingPage) {
          next[userId] = { userName, timestamp: Date.now() };
        } else {
          delete next[userId];
        }
        return next;
      });
    };

    window.addEventListener('signalr-user-presence', handlePresence);

    const cleanupInterval = setInterval(() => {
      setActiveCoShoppers(prev => {
        const next = { ...prev };
        const now = Date.now();
        let changed = false;
        for (const [uid, shopper] of Object.entries(next)) {
          if (now - shopper.timestamp > 10000) {
            delete next[uid];
            changed = true;
          }
        }
        return changed ? next : prev;
      });
    }, 4000);

    return () => {
      clearInterval(interval);
      clearInterval(cleanupInterval);
      window.removeEventListener('signalr-user-presence', handlePresence);
      sendPresenceNotification(profileId, currentUser.id, currentUser.name || currentUser.email, false);
    };
  }, [currentUser, profileId]);

  /**
   * `silent`: recarrega sem acender o esqueleto de carregamento. Usado nos refreshes de fundo
   * (evento realtime do SignalR) — o backend faz broadcast da mudança e o PRÓPRIO cliente que a
   * causou recebe de volta, então a lista piscava vazia por uma fração de segundo a cada marcação.
   */
  const loadShoppingList = useCallback(async (options?: { silent?: boolean }) => {
    if (!options?.silent) setLoading(true);
    try {
      let data: ShoppingItem[] = [];
      if (isOnline()) {
        data = await shoppingApi.getAll();
        setItems(data || []);
        await setLocalShopping(data || []);
      } else {
        data = await getLocalShopping();
        setItems(data || []);
      }

      const tags = new Set<string>();
      data.forEach(item => { item.tags?.forEach(t => tags.add(t)); });
      recipeTagsRef.current.forEach(t => tags.add(t)); // tags de receita já carregadas (F8)

      setAllTags(Array.from(tags));
      syncShoppingWidgetData(data).catch(() => {});
    } catch (err) {
      console.error('Erro ao carregar lista de compras:', err);
      try {
        const cached = await getLocalShopping();
        setItems(cached || []);
      } catch { /* sem cache local disponível */ }
    }
    if (!options?.silent) setLoading(false);
  }, []);

  // Tags de receita carregadas uma única vez (não a cada reload de compras — F8). Uma nova receita
  // criada nesta sessão entra em allTags no próximo reload de compras; recarregar tudo por evento
  // realtime não se justifica.
  useEffect(() => {
    let cancelled = false;
    if (!isOnline()) return;
    recipesApi.getAll()
      .then(recipes => {
        if (cancelled) return;
        recipeTagsRef.current = Array.from(new Set(recipes.flatMap(r => r.tags ?? [])));
        setAllTags(prev => Array.from(new Set([...prev, ...recipeTagsRef.current])));
      })
      .catch(e => console.error('Erro ao carregar tags de receitas:', e));
    return () => { cancelled = true; };
  }, []);

  useEffect(() => {
    loadShoppingList();
    // Refresh de fundo: sem esqueleto (evita o pisca-pisca ao receber o próprio broadcast).
    const handleSync = () => loadShoppingList({ silent: true });
    window.addEventListener('shopping-sync-updated', handleSync);
    return () => window.removeEventListener('shopping-sync-updated', handleSync);
  }, [loadShoppingList]);

  const addCustomListName = useCallback((name: string) => {
    if (name && !customListNames.includes(name) && name !== 'Geral') {
      setCustomListNames(prev => [...prev, name]);
    }
  }, [customListNames]);

  const removeCustomListName = useCallback((name: string) => {
    setCustomListNames(prev => prev.filter(n => n !== name));
    if (selectedListName === name) {
      setSelectedListName('Geral');
    }
  }, [selectedListName]);

  return {
    items,
    loading,
    allTags,
    selectedListName,
    setSelectedListName,
    customListNames,
    addCustomListName,
    removeCustomListName,
    activeCoShoppers,
    loadShoppingList,
    setLoading,
    setItems
  };
}
