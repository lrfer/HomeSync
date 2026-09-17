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
import { PageHeader } from '../components/ui';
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
  const alert = useCallback((msg: string) => showMessage(showSnackbar, msg), [showSnackbar]);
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
  }, [scopeTagId, t, setLoading, showSnackbar, loadShoppingList, loadTags, alert]);

  /**
   * D6: marcar persiste na hora — é o que torna o co-op real. Otimista, com rollback.
   * Vai por PATCH só com a flag: o PUT completo levava a cópia local inteira e sobrescrevia
   * preço/categoria que o outro comprador tivesse acabado de editar.
   */
  const handleToggleCheck = useCallback(async (item: ShoppingItem, isChecked: boolean) => {
    if (!item.id) return;
    const updated = { ...item, isChecked, checkedAt: isChecked ? new Date().toISOString() : null };

    setItems(prev => prev.map(i => i.id === item.id ? updated : i));

    try {
      await shoppingApi.setChecked(item.id, isChecked);
    } catch (error) {
      setItems(prev => prev.map(i => i.id === item.id ? item : i)); // Rollback
      const errMessage = error instanceof Error ? error.message : String(error);
      alert(t('list.updateError') + errMessage);
    }
  }, [setItems, t, alert]);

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
  }, [t, loadShoppingList, loadTags, alert]);

  const itemsInScope = useMemo(() => items.filter(isInScope), [items, isInScope]);

  // A LISTA mostra o que ainda falta comprar; o MODO COMPRAS mostra também os já marcados
  // (riscados) — quem marca precisa continuar vendo o que o outro comprador já pegou.
  const pendingItems = useMemo(() => itemsInScope.filter(item => !item.isChecked), [itemsInScope]);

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

      <PageHeader title={t('list.title')} />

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
        <div className={`glass-card ${styles.cardHeader}`}>
          <div className={styles.listSelectorTextContainer}>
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
          profileId={profileId}
          scopeTagId={scopeTagId}
          onReload={loadShoppingList}
        />
      )}

      {activeTab === 'expenses' && (
        <ExpensesReport profileId={profileId} />
      )}
    </div>
  );
}
