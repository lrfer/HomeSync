import { useState, useRef } from 'react';
import { ShoppingItem } from '../types';

interface UseShoppingOverlayOptions {
  filteredItems: ShoppingItem[];
  onToggleCheck: (item: ShoppingItem) => Promise<void>;
  onFinishShoppingFromMode: (checkedIds: Set<string>, onSuccess: () => void) => void;
  onReload: () => void;
  onExitMode: () => void;
}

export function useShoppingOverlay({
  filteredItems,
  onToggleCheck,
  onFinishShoppingFromMode,
  onReload,
  onExitMode,
}: UseShoppingOverlayOptions) {
  const [checkedIds, setCheckedIds] = useState<Set<string>>(new Set());
  const [showExitModal, setShowExitModal] = useState(false);
  const [markingBought, setMarkingBought] = useState(false);
  const lastTapRef = useRef<{ id: string; time: number } | null>(null);

  function handleShoppingTap(itemId: string) {
    const isChecked = checkedIds.has(itemId);
    const now = Date.now();

    if (!isChecked) {
      setCheckedIds(prev => new Set([...prev, itemId]));
      lastTapRef.current = { id: itemId, time: now };
      if ('vibrate' in navigator) navigator.vibrate(30);
    } else {
      const last = lastTapRef.current;
      if (last && last.id === itemId && now - last.time < 400) {
        setCheckedIds(prev => { const next = new Set(prev); next.delete(itemId); return next; });
        lastTapRef.current = null;
        if ('vibrate' in navigator) navigator.vibrate([20, 20]);
      } else {
        lastTapRef.current = { id: itemId, time: now };
      }
    }
  }

  function handleExitPress() {
    if (checkedIds.size === 0) { onExitMode(); return; }
    setShowExitModal(true);
  }

  async function handleConfirmExit(markAsBought: boolean) {
    setShowExitModal(false);
    if (markAsBought && checkedIds.size > 0) {
      setMarkingBought(true);
      const itemsToMark = filteredItems.filter(i => i.id && checkedIds.has(i.id));
      for (const item of itemsToMark) {
        try { await onToggleCheck(item); }
        catch (e) { console.error('Erro ao marcar item como comprado:', item.name, e); }
      }
      setMarkingBought(false);
      onReload();
    }
    setCheckedIds(new Set());
    lastTapRef.current = null;
    onExitMode();
  }

  function finish() {
    onFinishShoppingFromMode(checkedIds, () => {
      setCheckedIds(new Set());
      onExitMode();
    });
  }

  return {
    checkedIds,
    showExitModal,
    setShowExitModal,
    markingBought,
    handleShoppingTap,
    handleExitPress,
    handleConfirmExit,
    finish,
  };
}
