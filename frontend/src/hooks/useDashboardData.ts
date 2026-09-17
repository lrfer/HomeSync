import { useState, useEffect } from 'react';
import { shoppingApi, pantryApi } from '../services/api';
import { PantryItem, ShoppingItem, PurchaseRecord } from '../types';
import { getLocalPantry, getLocalShopping } from '../services/offlineSync';

export interface MonthlyExpense {
  label: string;
  totalSpent: number;
  itemCount: number;
}

export function useDashboardData(profileId: string | null) {
  const [loading, setLoading] = useState(true);
  const [totalSpent, setTotalSpent] = useState(0);
  const [recentExpenses, setRecentExpenses] = useState<PurchaseRecord[]>([]);
  const [pantryItems, setPantryItems] = useState<PantryItem[]>([]);
  const [expiringItems, setExpiringItems] = useState<PantryItem[]>([]);
  const [shoppingList, setShoppingList] = useState<ShoppingItem[]>([]);
  const [monthlyExpenses, setMonthlyExpenses] = useState<MonthlyExpense[]>([]);

  useEffect(() => {
    // Guarda de corrida (R22-P1): ao trocar de perfil ou desmontar, a carga anterior
    // não pode sobrescrever o estado com dados stale nem fazer setState pós-unmount.
    let cancelled = false;
    async function load() {
      setLoading(true);
      try {
        const today = new Date().toISOString().split('T')[0];
        const thirtyDaysAgo = new Date(Date.now() - 30 * 24 * 60 * 60 * 1000).toISOString().split('T')[0];

        const [expenseData, pantryData, expiring, shopData, monthly] = await Promise.all([
          shoppingApi.getExpenses(thirtyDaysAgo, today),
          pantryApi.getAll(),
          pantryApi.getExpiring(7),
          shoppingApi.getAll(),
          shoppingApi.getMonthlyExpenses(6),
        ]);

        if (cancelled) return;
        setTotalSpent(expenseData?.totalSpent || 0);
        setRecentExpenses(expenseData?.records || []);
        setPantryItems(pantryData || []);
        setExpiringItems(expiring || []);
        setShoppingList(shopData || []);
        setMonthlyExpenses(monthly || []);
      } catch {
        console.error('Erro ao carregar dashboard, tentando cache local...');
        try {
          const [cachedPantry, cachedShopping] = await Promise.all([
            getLocalPantry(),
            getLocalShopping(),
          ]);
          if (cancelled) return;
          setPantryItems(cachedPantry || []);
          setShoppingList(cachedShopping || []);
          setExpiringItems((cachedPantry || []).filter((item: PantryItem) =>
            item.expirationDate &&
            new Date(item.expirationDate).getTime() - Date.now() < 7 * 24 * 60 * 60 * 1000
          ));
        } catch (cacheErr) {
          console.error('Falha também no cache local:', cacheErr);
        }
      }
      if (!cancelled) setLoading(false);
    }
    load();
    return () => { cancelled = true; };
  }, [profileId]);

  return { loading, totalSpent, recentExpenses, pantryItems, expiringItems, shoppingList, monthlyExpenses };
}
