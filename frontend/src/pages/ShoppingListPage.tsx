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

      <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 'var(--space-md)', flexWrap: 'wrap', gap: 'var(--space-sm)' }}>
        <h1 className="section-title" style={{ margin: 0 }}>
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
        <div className="glass-card flex justify-between items-center" style={{ padding: 'var(--space-sm) var(--space-md)', marginBottom: 'var(--space-md)', gap: 'var(--space-md)', flexWrap: 'wrap' }}>
          <button
              onClick={() => setIsListSelectorOpen(true)}
              className="flex items-center gap-2 bg-[var(--bg-secondary)] p-2 rounded-lg border border-[var(--border-color)] hover:bg-[var(--bg-hover)] transition-colors"
            >
              <div className="flex flex-col">
                <span className="text-xs text-[var(--text-secondary)]">{t('list.currentList', 'Lista Atual')}</span>
                <span className="font-bold text-sm leading-tight truncate max-w-[120px]">
                  {selectedListName}
                </span>
              </div>
              <svg className="w-4 h-4 ml-1 flex-shrink-0" fill="none" viewBox="0 0 24 24" stroke="currentColor">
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
          <div className="flex flex-col gap-2 p-2">
            <Button
              variant={selectedListName === 'Geral' ? 'primary' : 'ghost'}
              onClick={() => { setSelectedListName('Geral'); setIsListSelectorOpen(false); }}
              className="justify-start w-full"
            >
              {t('list.general', 'Geral')}
            </Button>
            {customListNames.map(name => (
              <div key={name} className="flex gap-2">
                <Button
                  variant={selectedListName === name ? 'primary' : 'ghost'}
                  onClick={() => { setSelectedListName(name); setIsListSelectorOpen(false); }}
                  className="justify-start flex-1"
                >
                  {name}
                </Button>
                <Button
                  variant="danger"
                  onClick={() => removeCustomListName(name)}
                  className="flex-none px-3"
                >
                  ✕
                </Button>
              </div>
            ))}
            <div className="h-px bg-[var(--border-color)] my-2" />
            <Button
              variant="ghost"
              onClick={() => { setIsListSelectorOpen(false); setIsNewListModalOpen(true); }}
              className="justify-center text-[var(--accent-primary)]"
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
                style={{ width: '100%', padding: '10px', background: 'var(--bg-primary)', border: '1px solid var(--border-color)', borderRadius: 'var(--border-radius-md)', color: 'var(--text-primary)', outline: 'none' }}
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
            <div className="flex gap-md" style={{ marginTop: 'var(--space-sm)' }}>
              <Button variant="secondary" style={{ flex: 1 }} onClick={() => setIsNewListModalOpen(false)}>{t('common:action.cancel')}</Button>
              <Button
                variant="primary"
                style={{ flex: 1 }}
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
          style={{
            position: 'fixed',
            bottom: '80px',
            left: '50%',
            zIndex: 90,
            width: 'calc(100% - 32px)',
            maxWidth: '480px',
            opacity: showFinishButton ? 1 : 0,
            transform: showFinishButton ? 'translate(-50%, 0)' : 'translate(-50%, 20px)',
            transition: 'opacity 0.3s ease, transform 0.3s ease',
            pointerEvents: showFinishButton ? 'auto' : 'none',
          }}
        >
          <Button
            variant="primary"
            size="lg"
            onClick={() => handleFinishShopping()}
            style={{ width: '100%', borderRadius: 'var(--border-radius-lg)', boxShadow: 'var(--shadow-glow)' }}
          >
            {t('list.finishList')}
          </Button>
        </div>
      )}
    </div>
  );
}
