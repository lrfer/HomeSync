import { useState, useEffect, useMemo, useCallback } from 'react';
import { shoppingApi } from '../services/api';
import { ShoppingItem } from '../types';
import { useSnackbar } from '../context/SnackbarContext';
import { showMessage } from '../utils/showMessage';
import { ConfirmDialog } from '../components/ConfirmDialog';
import { CoShoppersBadge } from '../components/shopping/CoShoppersBadge';
import { ShoppingChecklist } from '../components/shopping/ShoppingChecklist';
import { PurchaseHistory } from '../components/shopping/PurchaseHistory';
import { ExpensesReport } from '../components/shopping/ExpensesReport';
import { Modal } from '../components/Modal';
import { Button } from '../components/ui';
import { useTranslation } from 'react-i18next';
import { useShoppingList } from '../hooks/useShoppingList';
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
    allTags,
    selectedListName,
    setSelectedListName,
    customListNames,
    addCustomListName,
    removeCustomListName,
    activeCoShoppers,
    loadShoppingList,
    setItems
  } = useShoppingList(profileId);



  const handleFinishShopping = useCallback(async (modeCheckedIds?: Set<string>, onSuccess?: () => void) => {
    // Finalizar APAGA a lista inteira e só o que foi marcado vai para a dispensa. Se sobrou item
    // não marcado, o aviso genérico não deixa isso claro — avisa quantos serão descartados.
    const itemsOfList = items.filter(item => (item.listName || 'Geral') === selectedListName);
    const uncheckedCount = modeCheckedIds
      ? itemsOfList.filter(item => !item.id || !modeCheckedIds.has(item.id)).length
      : itemsOfList.filter(item => !item.isChecked).length;

    setConfirmState({
      title: uncheckedCount > 0 ? t('finishModal.pendingTitle') : t('finishModal.title'),
      message: uncheckedCount > 0
        ? t('finishModal.pendingMessage', { count: uncheckedCount })
        : t('finishModal.message'),
      danger: true,
      onConfirm: async () => {
        setConfirmState(null);
        setLoading(true);
        try {
          const activeListItems = items.filter(item => (item.listName || 'Geral') === selectedListName);
          const checkedIds = modeCheckedIds
            ? activeListItems.filter(item => item.id && modeCheckedIds.has(item.id)).map(item => item.id!)
            : activeListItems.filter(item => item.isChecked).map(item => item.id!).filter(Boolean);

          await shoppingApi.finish(selectedListName, checkedIds);
          showSnackbar(t('list.finishSuccess'), 'success');
          await loadShoppingList();
          onSuccess?.();
        } catch (error) {
          const errMessage = error instanceof Error ? error.message : String(error);
          alert(t('list.finishError') + errMessage);
        }
        setLoading(false);
      }
    });
  }, [items, selectedListName, t, setLoading, showSnackbar, loadShoppingList]);

  const [newListName, setNewListName] = useState('');
  const [isNewListModalOpen, setIsNewListModalOpen] = useState(false);
  const [isListSelectorOpen, setIsListSelectorOpen] = useState(false);

  const [selectedTag, setSelectedTag] = useState('');

  const handleToggleCheck = useCallback(async (item: ShoppingItem) => {
    if (!item.id) return;
    const updated = { ...item, isChecked: !item.isChecked };

    // Optimistic update
    setItems(prev => prev.map(i => i.id === item.id ? updated : i));

    try {
      await shoppingApi.update(item.id, updated);
      // loadShoppingList(); // Removido para ganho de performance (Update Otimista já refletiu)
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
        } catch (error) {
          const errMessage = error instanceof Error ? error.message : String(error);
          alert(t('item.deleteError') + errMessage);
        }
      },
    });
  }, [t, loadShoppingList]);

  const activeListItems = useMemo(() => items.filter(item => (item.listName || 'Geral') === selectedListName), [items, selectedListName]);
  const pendingItems = useMemo(() => activeListItems.filter(item => !item.isChecked), [activeListItems]);

  // A LISTA mostra todos os itens (marcados inclusive) — marcar o checkbox não pode sumir com o
  // item; ele só fica riscado/marcado. Antes a lista renderizava só os pendentes.
  const checklistItems = useMemo(
    () => activeListItems.filter(item => !selectedTag || item.tags?.includes(selectedTag)),
    [activeListItems, selectedTag]
  );

  // O MODO COMPRAS (overlay) lista só o que falta comprar.
  const filteredItems = useMemo(() => pendingItems.filter(item => !selectedTag || item.tags?.includes(selectedTag)), [pendingItems, selectedTag]);

  const groupedPurchases = useMemo(() => {
    const result: Record<string, ShoppingItem[]> = {};
    activeListItems
      .filter(item => item.isChecked)
      .forEach(item => {
        const dateStr = item.checkedAt
          ? new Date(item.checkedAt).toLocaleDateString('pt-BR')
          : new Date(item.createdAt!).toLocaleDateString('pt-BR');
        if (!result[dateStr]) result[dateStr] = [];
        result[dateStr].push(item);
      });
    return result;
  }, [activeListItems]);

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
          <button
            onClick={() => setIsListSelectorOpen(true)}
            className={`flex items-center ${styles.listSelectorBtn}`}
          >
            <div className={`flex flex-col ${styles.listSelectorTextContainer}`}>
              <span className={styles.listSelectorSub}>{t('list.currentList', 'Lista Atual')}</span>
              <span className={styles.listSelectorName}>
                {selectedListName}
              </span>
            </div>
            <svg className={styles.chevronIcon} fill="none" viewBox="0 0 24 24" stroke="currentColor">
              <path strokeLinecap="round" strokeLinejoin="round" strokeWidth={2} d="M19 9l-7 7-7-7" />
            </svg>
          </button>
          <CoShoppersBadge activeCoShoppers={activeCoShoppers} />
        </div>
      )}

      {activeTab === 'list' && (
        <ShoppingChecklist
          filteredItems={checklistItems}
          shoppingModeItems={filteredItems}
          loading={loading}
          allTags={allTags}
          selectedTag={selectedTag}
          onTagChange={setSelectedTag}
          onToggleCheck={handleToggleCheck}
          onDeleteItem={handleDeleteItem}
          profileId={profileId}
          selectedListName={selectedListName}
          onReload={loadShoppingList}
          onFinishShoppingFromMode={handleFinishShopping}
        />
      )}

      {activeTab === 'purchases' && (
        <PurchaseHistory
          groupedPurchases={groupedPurchases}
          profileId={profileId}
          selectedListName={selectedListName}
          onDeleteItem={handleDeleteItem}
          onReload={loadShoppingList}
        />
      )}

      {activeTab === 'expenses' && (
        <ExpensesReport profileId={profileId} />
      )}

      <Modal
        isOpen={isListSelectorOpen}
        onClose={() => setIsListSelectorOpen(false)}
        title="Selecionar Lista"
      >
        <div className={`flex flex-col ${styles.modalBody}`}>
          <Button
            variant={selectedListName === 'Geral' ? 'primary' : 'ghost'}
            onClick={() => { setSelectedListName('Geral'); setIsListSelectorOpen(false); }}
            className={styles.fullWidthLeftBtn}
          >
            {t('list.general', 'Geral')}
          </Button>
          {customListNames.map(name => (
            <div key={name} className={`flex ${styles.flexRowGap}`}>
              <Button
                variant={selectedListName === name ? 'primary' : 'ghost'}
                onClick={() => { setSelectedListName(name); setIsListSelectorOpen(false); }}
                className={styles.flex1LeftBtn}
              >
                {name}
              </Button>
              <Button
                variant="danger"
                onClick={() => removeCustomListName(name)}
                className={styles.noFlexPaddingBtn}
              >
                ✕
              </Button>
            </div>
          ))}
          <div className={styles.divider} />
          <Button
            variant="ghost"
            onClick={() => { setIsListSelectorOpen(false); setIsNewListModalOpen(true); }}
            className={styles.centerAccentBtn}
          >
            + {t('list.newList', 'Nova Lista')}
          </Button>
        </div>
      </Modal>

      <Modal isOpen={isNewListModalOpen} onClose={() => setIsNewListModalOpen(false)} title={t('list.createList')} maxWidth={400}>
        <div className="flex flex-col gap-sm">
          <div>
            <label className="form-label">{t('list.listName')}</label>
            <input
              type="text"
              placeholder={t('list.listNamePlaceholder')}
              value={newListName}
              onChange={(e) => setNewListName(e.target.value)}
              className={styles.modalInput}
              required
              onKeyDown={(e) => {
                if (e.key === 'Enter') {
                  if (newListName.trim()) {
                    const nameVal = newListName.trim();
                    addCustomListName(nameVal);
                    setSelectedListName(nameVal);
                    setNewListName('');
                    setIsNewListModalOpen(false);
                  }
                }
              }}
            />
          </div>
          <div className={`flex gap-md ${styles.modalActions}`}>
            <Button variant="secondary" className={styles.flex1} onClick={() => setIsNewListModalOpen(false)}>{t('common:action.cancel')}</Button>
            <Button
              variant="primary"
              className={styles.flex1}
              onClick={() => {
                if (newListName.trim()) {
                  const nameVal = newListName.trim();
                  addCustomListName(nameVal);
                  setSelectedListName(nameVal);
                  setNewListName('');
                  setIsNewListModalOpen(false);
                }
              }}
            >
              {t('list.createAndActivate')}
            </Button>
          </div>
        </div>
      </Modal>

      {/* "Finalizar compras" vive APENAS no modo compras (Start Shopping → overlay). Na tela de
          lista ele não faz sentido: finalizar apaga a lista inteira e só o que foi marcado vai
          para a dispensa — ação fácil de disparar sem querer aqui. */}
    </div>
  );
}
