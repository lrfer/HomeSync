import { useState, useEffect, useRef } from 'react';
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
    loadShoppingList
  } = useShoppingList(profileId);

  const [showFinishButton, setShowFinishButton] = useState(true);
  const scrollTimeoutRef = useRef<ReturnType<typeof setTimeout> | null>(null);

  useEffect(() => {
    const mainContent = document.querySelector('.main-content');
    if (!mainContent) return;

    const handleScroll = () => {
      setShowFinishButton(false);

      if (scrollTimeoutRef.current) clearTimeout(scrollTimeoutRef.current);
      scrollTimeoutRef.current = setTimeout(() => {
        setShowFinishButton(true);
      }, 500);
    };

    mainContent.addEventListener('scroll', handleScroll);
    return () => {
      mainContent.removeEventListener('scroll', handleScroll);
      if (scrollTimeoutRef.current) clearTimeout(scrollTimeoutRef.current);
    };
  }, []);

  async function handleFinishShopping(modeCheckedIds?: Set<string>, onSuccess?: () => void) {
    setConfirmState({
      title: t('finishModal.title'),
      message: t('finishModal.message'),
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
        } catch (err: any) {
          alert(t('list.finishError') + err.message);
        }
        setLoading(false);
      }
    });
  }

  const [newListName, setNewListName] = useState('');
  const [isNewListModalOpen, setIsNewListModalOpen] = useState(false);
  const [isListSelectorOpen, setIsListSelectorOpen] = useState(false);

  const [selectedTag, setSelectedTag] = useState('');

  async function handleToggleCheck(item: ShoppingItem) {
    if (!item.id) return;
    const updated = { ...item, isChecked: !item.isChecked };

    try {
      await shoppingApi.update(item.id, updated);
      loadShoppingList();
    } catch (err: any) {
      alert(t('list.updateError') + err.message);
    }
  }


  function handleDeleteItem(id: string) {
    setConfirmState({
      title: t('item.deleteTitle'),
      message: t('item.deleteMessage'),
      danger: true,
      onConfirm: async () => {
        setConfirmState(null);
        try {
          await shoppingApi.delete(id);
          loadShoppingList();
        } catch (err: any) {
          alert(t('item.deleteError') + err.message);
        }
      },
    });
  }

  const activeListItems = items.filter(item => (item.listName || 'Geral') === selectedListName);
  const pendingItems = items.filter(item => !item.isChecked && (item.listName || 'Geral') === selectedListName);
  const filteredItems = pendingItems.filter(item => !selectedTag || item.tags?.includes(selectedTag));

  const groupedPurchases: Record<string, ShoppingItem[]> = {};
  items
    .filter(item => item.isChecked && (item.listName || 'Geral') === selectedListName)
    .forEach(item => {
      const dateStr = item.checkedAt
        ? new Date(item.checkedAt).toLocaleDateString('pt-BR')
        : new Date(item.createdAt!).toLocaleDateString('pt-BR');
      if (!groupedPurchases[dateStr]) groupedPurchases[dateStr] = [];
      groupedPurchases[dateStr].push(item);
    });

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
          filteredItems={filteredItems}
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

      {activeTab === 'list' && activeListItems.length > 0 && (
        <div
          className={styles.finishBtnWrapper}
          style={{
            opacity: showFinishButton ? 1 : 0,
            transform: showFinishButton ? 'translate(-50%, 0)' : 'translate(-50%, 20px)',
            pointerEvents: showFinishButton ? 'auto' : 'none',
          }}
        >
          <Button
            variant="primary"
            size="lg"
            onClick={() => handleFinishShopping()}
            className={styles.finishBtn}
          >
            {t('list.finishList')}
          </Button>
        </div>
      )}
    </div>
  );
}
