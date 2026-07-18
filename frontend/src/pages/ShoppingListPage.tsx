import { useState, useMemo, useCallback } from 'react';
import { shoppingApi } from '../services/api';
import { ShoppingItem } from '../types';
import { useSnackbar } from '../context/SnackbarContext';
import { showMessage } from '../utils/showMessage';
import { ConfirmDialog } from '../components/ConfirmDialog';
import { CoShoppersBadge } from '../components/shopping/CoShoppersBadge';
import { ShoppingChecklist } from '../components/shopping/ShoppingChecklist';
import { PurchaseHistory } from '../components/shopping/PurchaseHistory';
import { ExpensesReport } from '../components/shopping/ExpensesReport';
import { useTranslation } from 'react-i18next';
import { useShoppingList } from '../hooks/useShoppingList';
import { useShoppingTags } from '../hooks/useShoppingTags';
import styles from './ShoppingListPage.module.css';

interface ShoppingListPageProps {
  profileId: string | null;
}

export default function ShoppingListPage({ profileId }: ShoppingListPageProps) {
  const { showSnackbar } = useSnackbar();
  const { t } = useTranslation(['shopping', 'common']);
  const alert = (msg: string) => showMessage(showSnackbar, msg);
  const [confirmState, setConfirmState] = useState<{ title: string; message: string; danger?: boolean; onConfirm: () => void } | null>(null);

  const [activeTab, setActiveTab] = useState<'list' | 'purchases' | 'expenses'>('list');

  const {
    items,
    loading,
    setLoading,
    activeCoShoppers,
    loadShoppingList,
    setItems,
  } = useShoppingList(profileId);

  const {
    tags,
    loadTags,
    scopeTagId,
    setScopeTagId,
    scopeName,
    isInScope,
    hasScopeChoice,
    subtagsOfScope,
    rootIdOfScope,
  } = useShoppingTags(profileId);

  /**
   * Finalizar leva SÓ o que foi marcado; o não-marcado permanece a menos que o usuário escolha
   * removê-lo no modal (D7). O escopo garante que a compra de uma pessoa não apague os itens que
   * outra ainda vai comprar.
   */
  const handleFinishShopping = useCallback(async (
    checkedIds: Set<string>,
    removeUnchecked: boolean,
    onSuccess?: () => void,
  ) => {
    setLoading(true);
    try {
      await shoppingApi.finish(scopeTagId, Array.from(checkedIds), removeUnchecked);
      showSnackbar(t('list.finishSuccess'), 'success');
      await loadShoppingList();
      await loadTags();
      onSuccess?.();
    } catch (error) {
      const errMessage = error instanceof Error ? error.message : String(error);
      alert(t('list.finishError') + errMessage);
    }
    setLoading(false);
  }, [scopeTagId, t, setLoading, showSnackbar, loadShoppingList, loadTags]);

  /** D6: marcar persiste na hora — é o que torna o co-op real. Otimista, com rollback. */
  const handleToggleCheck = useCallback(async (item: ShoppingItem, isChecked: boolean) => {
    if (!item.id) return;
    const updated = { ...item, isChecked };

    setItems(prev => prev.map(i => i.id === item.id ? updated : i));

    try {
      await shoppingApi.update(item.id, updated);
    } catch (error) {
      setItems(prev => prev.map(i => i.id === item.id ? item : i)); // Rollback
      const errMessage = error instanceof Error ? error.message : String(error);
      alert(t('list.updateError') + errMessage);
    }
  }, [setItems, t]);

  const handleDeleteItem = useCallback((id: string) => {
    setConfirmState({
      title: t('item.deleteTitle'),
      message: t('item.deleteMessage'),
      danger: true,
      onConfirm: async () => {
        setConfirmState(null);
        try {
          await shoppingApi.delete(id);
          loadShoppingList();
          loadTags();
        } catch (error) {
          const errMessage = error instanceof Error ? error.message : String(error);
          alert(t('item.deleteError') + errMessage);
        }
      },
    });
  }, [t, loadShoppingList, loadTags]);

  const itemsInScope = useMemo(() => items.filter(isInScope), [items, isInScope]);

  // A LISTA mostra o que ainda falta comprar; o MODO COMPRAS mostra também os já marcados
  // (riscados) — quem marca precisa continuar vendo o que o outro comprador já pegou.
  const pendingItems = useMemo(() => itemsInScope.filter(item => !item.isChecked), [itemsInScope]);

  const groupedPurchases = useMemo(() => {
    const result: Record<string, ShoppingItem[]> = {};
    itemsInScope
      .filter(item => item.isChecked)
      .forEach(item => {
        const dateStr = item.checkedAt
          ? new Date(item.checkedAt).toLocaleDateString('pt-BR')
          : new Date(item.createdAt!).toLocaleDateString('pt-BR');
        if (!result[dateStr]) result[dateStr] = [];
        result[dateStr].push(item);
      });
    return result;
  }, [itemsInScope]);

  return (
    <div>
      {confirmState && (
        <ConfirmDialog
          title={confirmState.title}
          message={confirmState.message}
          danger={confirmState.danger}
          onConfirm={confirmState.onConfirm}
          onCancel={() => setConfirmState(null)}
        />
      )}

      <div className={styles.headerRow}>
        <h1 className={`section-title ${styles.title}`}>
          <span className="text-gradient">{t('list.title')}</span>
        </h1>
      </div>

      <div className="tab-bar">
        {(['list', 'purchases', 'expenses'] as const).map((tab) => {
          const labels = { list: t('list.tabList'), purchases: t('list.tabPurchases'), expenses: t('list.tabExpenses') };
          return (
            <button
              key={tab}
              className={`tab-bar-btn ${activeTab === tab ? 'active' : ''}`}
              onClick={() => setActiveTab(tab)}
            >
              {labels[tab]}
            </button>
          );
        })}
      </div>

      {activeTab !== 'expenses' && (
        <div className={`glass-card flex justify-between items-center ${styles.cardHeader}`}>
          <div className={`flex flex-col ${styles.listSelectorTextContainer}`}>
            <span className={styles.listSelectorSub}>{t('list.currentList')}</span>
            <span className={styles.listSelectorName}>{scopeName ?? t('checklist.filterAll')}</span>
          </div>
          <CoShoppersBadge activeCoShoppers={activeCoShoppers} />
        </div>
      )}

      {activeTab === 'list' && (
        <ShoppingChecklist
          listItems={pendingItems}
          shoppingModeItems={itemsInScope}
          loading={loading}
          tags={tags}
          scopeTagId={scopeTagId}
          rootIdOfScope={rootIdOfScope}
          subtags={subtagsOfScope}
          onScopeChange={setScopeTagId}
          scopeName={scopeName ?? t('checklist.filterAll')}
          hasScopeChoice={hasScopeChoice}
          hasCoShoppers={Object.keys(activeCoShoppers).length > 0}
          onToggleCheck={handleToggleCheck}
          onDeleteItem={handleDeleteItem}
          profileId={profileId}
          onReload={() => { loadShoppingList(); loadTags(); }}
          onFinishShoppingFromMode={handleFinishShopping}
        />
      )}

      {activeTab === 'purchases' && (
        <PurchaseHistory
          groupedPurchases={groupedPurchases}
          profileId={profileId}
          selectedListName={scopeName ?? ''}
          onDeleteItem={handleDeleteItem}
          onReload={loadShoppingList}
        />
      )}

      {activeTab === 'expenses' && (
        <ExpensesReport profileId={profileId} />
      )}
    </div>
  );
}
