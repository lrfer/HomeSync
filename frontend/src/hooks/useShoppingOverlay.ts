import { useState, useRef, useEffect, useCallback, useMemo } from 'react';
import { ShoppingItem, ShoppingChangeNotification } from '../types';

/** Janela do duplo-toque para desmarcar um item já marcado. */
const DOUBLE_TAP_MS = 400;

export interface OverlayRow {
  item: ShoppingItem;
  isChecked: boolean;
  /**
   * D8: item que outro comprador já finalizou. Continua visível e riscado para quem ainda está
   * comprando — mas não é interativo nem entra no payload de finalização (entraria duas vezes
   * na dispensa).
   */
  isGhost: boolean;
  /** Quem finalizou, quando conhecido pelo evento realtime. */
  ghostBy?: string;
}

interface UseShoppingOverlayOptions {
  /** Itens do escopo, INCLUINDO os já marcados — quem marca some da lista, não do modo compras. */
  items: ShoppingItem[];
  /** Persiste a marcação IMEDIATAMENTE (D6) — é o que destrava o co-op de verdade. */
  onToggleCheck: (item: ShoppingItem, isChecked: boolean) => Promise<void>;
  onFinishShoppingFromMode: (checkedIds: Set<string>, onSuccess: () => void) => void;
  onExitMode: () => void;
}

export function useShoppingOverlay({
  items,
  onToggleCheck,
  onFinishShoppingFromMode,
  onExitMode,
}: UseShoppingOverlayOptions) {
  /**
   * Retrato dos itens no início da sessão. Serve para detectar o que SUMIU do servidor durante a
   * compra: sem ele, um item finalizado por outro comprador simplesmente desapareceria da tela no
   * meio do corredor, sem explicação.
   */
  // Estado, e não ref: o cálculo dos fantasmas é derivado dele durante o render, e um ref não
  // dispararia o recálculo (além de ser leitura de ref em render, que o lint barra).
  const [snapshot, setSnapshot] = useState<Map<string, ShoppingItem> | null>(null);

  /** Nome de quem finalizou, por item — vem do evento realtime, quando disponível. */
  const [ghostAuthors, setGhostAuthors] = useState<Record<string, string>>({});
  const [lastFinisher, setLastFinisher] = useState<string | undefined>(undefined);

  const [showExitModal, setShowExitModal] = useState(false);
  const [pendingIds, setPendingIds] = useState<Set<string>>(new Set());
  const pendingIdsRef = useRef(pendingIds);
  useEffect(() => { pendingIdsRef.current = pendingIds; }, [pendingIds]);
  const lastTapRef = useRef<{ id: string; time: number } | null>(null);

  useEffect(() => {
    if (snapshot) return;
    const map = new Map<string, ShoppingItem>();
    items.forEach(i => { if (i.id) map.set(i.id, i); });
    setSnapshot(map);
  }, [items, snapshot]);

  // Guarda quem finalizou para nomear os fantasmas. O evento chega ANTES do reload da lista,
  // então o autor precisa ficar retido até sabermos quais itens sumiram.
  useEffect(() => {
    const handler = (e: Event) => {
      const change = (e as CustomEvent<ShoppingChangeNotification>).detail;
      if (change?.action === 'finished' && change.userName) {
        setLastFinisher(change.userName);
      }
    };
    window.addEventListener('signalr-shopping-change', handler);
    return () => window.removeEventListener('signalr-shopping-change', handler);
  }, []);

  const presentIds = useMemo(() => new Set(items.map(i => i.id).filter(Boolean) as string[]), [items]);

  // Itens do retrato que não estão mais no servidor viraram fantasmas.
  const ghosts = useMemo(() => {
    if (!snapshot) return [] as ShoppingItem[];
    const result: ShoppingItem[] = [];
    snapshot.forEach((item, id) => {
      if (!presentIds.has(id)) result.push(item);
    });
    return result;
  }, [presentIds, snapshot]);

  useEffect(() => {
    if (ghosts.length === 0 || !lastFinisher) return;
    setGhostAuthors(prev => {
      const next = { ...prev };
      let changed = false;
      for (const g of ghosts) {
        if (g.id && !next[g.id]) { next[g.id] = lastFinisher; changed = true; }
      }
      return changed ? next : prev;
    });
  }, [ghosts, lastFinisher]);

  const rows: OverlayRow[] = useMemo(() => [
    ...items.map(item => ({ item, isChecked: item.isChecked, isGhost: false })),
    ...ghosts.map(item => ({
      item,
      isChecked: true,
      isGhost: true,
      ghostBy: item.id ? ghostAuthors[item.id] : undefined,
    })),
  ], [items, ghosts, ghostAuthors]);

  /** Marcados AINDA presentes — o fantasma fica de fora do payload de finalização (D8). */
  const checkedIds = useMemo(
    () => new Set(items.filter(i => i.isChecked && i.id).map(i => i.id!)),
    [items],
  );

  const uncheckedCount = useMemo(() => items.filter(i => !i.isChecked).length, [items]);

  const handleShoppingTap = useCallback(async (item: ShoppingItem) => {
    const id = item.id;
    if (!id || pendingIdsRef.current.has(id)) return;
    // Fantasma (D8): o item já não existe no servidor. O `pointer-events: none` da linha é
    // aparência; a garantia tem que estar aqui, senão um toque vira um PUT que só pode dar 404.
    if (!presentIds.has(id)) return;

    const now = Date.now();
    let nextChecked: boolean;

    if (!item.isChecked) {
      nextChecked = true;
      lastTapRef.current = { id, time: now };
      if ('vibrate' in navigator) navigator.vibrate(30);
    } else {
      const last = lastTapRef.current;
      const isDoubleTap = last && last.id === id && now - last.time < DOUBLE_TAP_MS;
      if (!isDoubleTap) {
        lastTapRef.current = { id, time: now };
        return;
      }
      nextChecked = false;
      lastTapRef.current = null;
      if ('vibrate' in navigator) navigator.vibrate([20, 20]);
    }

    setPendingIds(prev => new Set(prev).add(id));
    try {
      await onToggleCheck(item, nextChecked);
    } finally {
      setPendingIds(prev => { const next = new Set(prev); next.delete(id); return next; });
    }
  }, [onToggleCheck, presentIds]);

  // Sair não precisa mais perguntar "marcar como comprado?": a marcação já foi persistida a cada
  // toque (D6). O modal antigo existia só porque o estado era local e se perderia.
  const handleExitPress = useCallback(() => onExitMode(), [onExitMode]);

  const finish = useCallback(() => {
    onFinishShoppingFromMode(checkedIds, () => {
      // Sessão encerrada: o próximo modo compras tira um retrato novo.
      setSnapshot(null);
      setGhostAuthors({});
      onExitMode();
    });
  }, [checkedIds, onFinishShoppingFromMode, onExitMode]);

  return {
    rows,
    checkedIds,
    uncheckedCount,
    pendingIds,
    ghostCount: ghosts.length,
    showExitModal,
    setShowExitModal,
    handleShoppingTap,
    handleExitPress,
    finish,
  };
}
