import { useState, useEffect, useCallback } from 'react';
import { isOnline } from '../services/offlineSync';

export function useOfflineList<T>(
  fetchApi: () => Promise<T[]>,
  getLocal: () => Promise<T[]>,
  setLocal: (data: T[]) => Promise<void>,
  syncEventName?: string,
  deps: unknown[] = []
) {
  const [data, setData] = useState<T[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<Error | null>(null);

  const loadData = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      if (isOnline()) {
        const fetched = await fetchApi();
        setData(fetched || []);
        await setLocal(fetched || []);
      } else {
        const cached = await getLocal();
        setData(cached || []);
      }
    } catch (err: unknown) {
      setError(err as Error);
      try {
        const cached = await getLocal();
        setData(cached || []);
      } catch (cacheErr) {
        console.error('Falha ao obter dados offline:', cacheErr);
      }
    } finally {
      setLoading(false);
    }
  // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [fetchApi, getLocal, setLocal, ...deps]);

  useEffect(() => {
    loadData();
    if (syncEventName) {
      window.addEventListener(syncEventName, loadData);
      return () => window.removeEventListener(syncEventName, loadData);
    }
  }, [loadData, syncEventName]);

  return { data, setData, loading, error, reload: loadData };
}
