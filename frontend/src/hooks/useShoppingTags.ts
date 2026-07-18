import { useState, useEffect, useCallback, useMemo } from 'react';
import { tagsApi } from '../services/api';
import { Tag, ShoppingItem } from '../types';
import { isOnline, getLocalTags, setLocalTags } from '../services/offlineSync';

/**
 * Árvore de tags do perfil (2 níveis) e o escopo selecionado.
 *
 * A tag principal É a lista (D1): antes as "listas" eram nomes soltos no `localStorage` do
 * dispositivo, o que impedia qualquer compartilhamento com a família.
 */
export function useShoppingTags(profileId: string | null) {
  const [tags, setTags] = useState<Tag[]>([]);
  const [loadingTags, setLoadingTags] = useState(true);
  /** `null` = "Tudo" (sem escopo). Caso contrário, id de uma principal ou de uma subtag. */
  const [scopeTagId, setScopeTagId] = useState<string | null>(null);

  const loadTags = useCallback(async () => {
    try {
      if (isOnline()) {
        const data = await tagsApi.getTree();
        setTags(data || []);
        await setLocalTags(data || []);
      } else {
        setTags((await getLocalTags()) || []);
      }
    } catch (err) {
      console.error('Erro ao carregar tags:', err);
      try {
        setTags((await getLocalTags()) || []);
      } catch { /* sem cache local disponível */ }
    }
    setLoadingTags(false);
  }, []);

  useEffect(() => {
    loadTags();
    const handleSync = () => loadTags();
    window.addEventListener('shopping-sync-updated', handleSync);
    return () => window.removeEventListener('shopping-sync-updated', handleSync);
  }, [loadTags, profileId]);

  /** Índice plano id → tag, com o pai resolvido — evita varrer a árvore a cada consulta. */
  const byId = useMemo(() => {
    const map = new Map<string, { tag: Tag; parent: Tag | null }>();
    tags.forEach(root => {
      map.set(root.id, { tag: root, parent: null });
      root.children?.forEach(child => map.set(child.id, { tag: child, parent: root }));
    });
    return map;
  }, [tags]);

  /**
   * O escopo cobre a si mesmo e, se for principal, as subtags. É a mesma regra do backend —
   * duplicada aqui só para filtrar a lista em memória sem uma ida ao servidor.
   */
  const scopeIds = useMemo(() => {
    if (!scopeTagId) return null; // "Tudo"
    const entry = byId.get(scopeTagId);
    if (!entry) return new Set([scopeTagId]);
    const ids = new Set<string>([entry.tag.id]);
    entry.tag.children?.forEach(c => ids.add(c.id));
    return ids;
  }, [scopeTagId, byId]);

  const isInScope = useCallback(
    (item: ShoppingItem) => !scopeIds || (!!item.tagId && scopeIds.has(item.tagId)),
    [scopeIds],
  );

  /**
   * Zero atrito (Fase 5.1): só existe escolha a fazer se houver mais de uma principal ou alguma
   * subtag. Perfil que nunca configurou tags entra direto na compra.
   */
  const hasScopeChoice = useMemo(
    () => tags.length > 1 || tags.some(t => (t.children?.length ?? 0) > 0),
    [tags],
  );

  const scopeName = useMemo(() => {
    if (!scopeTagId) return null;
    return byId.get(scopeTagId)?.tag.name ?? null;
  }, [scopeTagId, byId]);

  /** Subtags da principal selecionada — a 2ª (e última) linha do menu. */
  const subtagsOfScope = useMemo(() => {
    if (!scopeTagId) return [];
    const entry = byId.get(scopeTagId);
    if (!entry) return [];
    // Numa subtag, a 2ª linha continua mostrando as irmãs (não se navega para um 3º nível).
    return entry.parent ? entry.parent.children ?? [] : entry.tag.children ?? [];
  }, [scopeTagId, byId]);

  /** Principal do escopo atual — usada para destacar a 1ª linha quando há subtag selecionada. */
  const rootIdOfScope = useMemo(() => {
    if (!scopeTagId) return null;
    const entry = byId.get(scopeTagId);
    return entry ? (entry.parent?.id ?? entry.tag.id) : null;
  }, [scopeTagId, byId]);

  return {
    tags,
    loadingTags,
    loadTags,
    scopeTagId,
    setScopeTagId,
    scopeName,
    scopeIds,
    isInScope,
    hasScopeChoice,
    subtagsOfScope,
    rootIdOfScope,
    byId,
  };
}
