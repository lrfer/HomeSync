import { useState, useEffect, useRef } from 'react';
import { shoppingApi, pantryApi, recipesApi } from '../services/api';
import { ShoppingItem, PantryItem, User } from '../types';
import { useSnackbar } from '../context/SnackbarContext';
import { showMessage } from '../utils/showMessage';
import { ConfirmDialog } from '../components/ConfirmDialog';
import { isOnline, getLocalShopping, setLocalShopping } from '../services/offlineSync';
import { sendPresenceNotification } from '../services/signalr';
import { CoShoppersBadge } from '../components/shopping/CoShoppersBadge';
import { syncShoppingWidgetData } from '../services/widgetSync';
import { ShoppingChecklist } from '../components/shopping/ShoppingChecklist';
import { PurchaseHistory } from '../components/shopping/PurchaseHistory';
import { ExpensesReport } from '../components/shopping/ExpensesReport';
import { Modal } from '../components/Modal';

interface ShoppingListPageProps {
  profileId: string | null;
}

export default function ShoppingListPage({ profileId }: ShoppingListPageProps) {
  const { showSnackbar } = useSnackbar();
  const alert = (msg: string) => showMessage(showSnackbar, msg);
  const [confirmState, setConfirmState] = useState<{ title: string; message: string; danger?: boolean; onConfirm: () => void } | null>(null);

  const [activeTab, setActiveTab] = useState<'list' | 'purchases' | 'expenses'>('list');
  const [items, setItems] = useState<ShoppingItem[]>([]);
  const [loading, setLoading] = useState(true);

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

  async function handleFinishShopping() {
    setConfirmState({
      title: 'Finalizar lista de compras?',
      message: 'Deseja realmente terminar as compras? Todos os itens marcados vão sair da lista e entrar na dispensa. Os itens que sobraram serão excluídos.',
      danger: true,
      onConfirm: async () => {
        setConfirmState(null);
        setLoading(true);
        try {
          const activeListItems = items.filter(item => (item.listName || 'Geral') === selectedListName);
          const checkedItems = activeListItems.filter(item => item.isChecked);

          for (const item of checkedItems) {
            await restockPantry(item);
          }

          for (const item of activeListItems) {
            if (item.id) {
              await shoppingApi.delete(item.id);
            }
          }

          showSnackbar('Lista finalizada com sucesso! Dispensa abastecida.', 'success');
          loadShoppingList();
        } catch (err: any) {
          alert('Erro ao finalizar lista: ' + err.message);
        }
        setLoading(false);
      }
    });
  }

  async function handleFinishShoppingFromMode(checkedIds: Set<string>, onSuccess: () => void) {
    setConfirmState({
      title: 'Finalizar lista de compras?',
      message: 'Deseja realmente terminar as compras? Todos os itens marcados vão sair da lista e entrar na dispensa. Os itens que sobraram serão excluídos.',
      danger: true,
      onConfirm: async () => {
        setConfirmState(null);
        setLoading(true);
        try {
          const activeListItems = items.filter(item => (item.listName || 'Geral') === selectedListName);
          const checkedItems = activeListItems.filter(item => item.id && checkedIds.has(item.id));

          for (const item of checkedItems) {
            await restockPantry(item);
          }

          for (const item of activeListItems) {
            if (item.id) {
              await shoppingApi.delete(item.id);
            }
          }

          showSnackbar('Lista finalizada com sucesso! Dispensa abastecida.', 'success');
          await loadShoppingList();
          onSuccess();
        } catch (err: any) {
          alert('Erro ao finalizar lista: ' + err.message);
        }
        setLoading(false);
      }
    });
  }

  // Co-shopping real-time presence
  const [currentUser, setCurrentUser] = useState<User | null>(null);
  const [activeCoShoppers, setActiveCoShoppers] = useState<Record<string, { userName: string; timestamp: number }>>({});

  // List management
  const [selectedListName, setSelectedListName] = useState('Geral');
  const [newListName, setNewListName] = useState('');
  const [isNewListModalOpen, setIsNewListModalOpen] = useState(false);
  const [isListSelectorOpen, setIsListSelectorOpen] = useState(false);
  const [customListNames, setCustomListNames] = useState<string[]>(() => {
    try {
      const saved = localStorage.getItem('customListNames');
      return saved ? JSON.parse(saved) : [];
    } catch {
      return [];
    }
  });

  const [selectedTag, setSelectedTag] = useState('');
  const [allTags, setAllTags] = useState<string[]>([]);

  useEffect(() => {
    try {
      const saved = localStorage.getItem('currentUser');
      if (saved) setCurrentUser(JSON.parse(saved));
    } catch (e) {
      console.error(e);
    }
  }, []);

  useEffect(() => {
    localStorage.setItem('customListNames', JSON.stringify(customListNames));
  }, [customListNames]);

  useEffect(() => {
    if (!currentUser || !profileId) return;

    sendPresenceNotification(profileId, currentUser.id, currentUser.name || currentUser.email, true);
    const interval = setInterval(() => {
      sendPresenceNotification(profileId, currentUser.id, currentUser.name || currentUser.email, true);
    }, 4000);

    const handlePresence = (e: Event) => {
      const customEvent = e as CustomEvent;
      const { userId, userName, isShoppingPage } = customEvent.detail;
      if (userId === currentUser.id) return;

      setActiveCoShoppers(prev => {
        const next = { ...prev };
        if (isShoppingPage) {
          next[userId] = { userName, timestamp: Date.now() };
        } else {
          delete next[userId];
        }
        return next;
      });
    };

    window.addEventListener('signalr-user-presence', handlePresence);

    const cleanupInterval = setInterval(() => {
      setActiveCoShoppers(prev => {
        const next = { ...prev };
        const now = Date.now();
        let changed = false;
        for (const [uid, shopper] of Object.entries(next)) {
          if (now - shopper.timestamp > 10000) {
            delete next[uid];
            changed = true;
          }
        }
        return changed ? next : prev;
      });
    }, 4000);

    return () => {
      clearInterval(interval);
      clearInterval(cleanupInterval);
      window.removeEventListener('signalr-user-presence', handlePresence);
      sendPresenceNotification(profileId, currentUser.id, currentUser.name || currentUser.email, false);
    };
  }, [currentUser, profileId]);

  useEffect(() => {
    loadShoppingList();
    const handleSync = () => loadShoppingList();
    window.addEventListener('shopping-sync-updated', handleSync);
    return () => window.removeEventListener('shopping-sync-updated', handleSync);
  }, [profileId]);

  async function loadShoppingList() {
    setLoading(true);
    try {
      let data: ShoppingItem[] = [];
      if (isOnline()) {
        data = await shoppingApi.getAll();
        setItems(data || []);
        await setLocalShopping(data || []);
      } else {
        data = await getLocalShopping();
        setItems(data || []);
      }

      const tags = new Set<string>();
      data.forEach(item => { item.tags?.forEach(t => tags.add(t)); });

      try {
        const recipes = isOnline() ? await recipesApi.getAll() : [];
        recipes.forEach(r => { r.tags?.forEach(t => tags.add(t)); });
      } catch (e) {
        console.error('Erro ao carregar tags de receitas:', e);
      }

      setAllTags(Array.from(tags));
      syncShoppingWidgetData(data).catch(() => {});
    } catch (err) {
      console.error('Erro ao carregar lista de compras:', err);
      try {
        const cached = await getLocalShopping();
        setItems(cached || []);
      } catch (cacheErr) {
        console.error(cacheErr);
      }
    }
    setLoading(false);
  }

  async function handleToggleCheck(item: ShoppingItem) {
    if (!item.id) return;
    const updated = { ...item, isChecked: !item.isChecked };

    try {
      await shoppingApi.update(item.id, updated);
      if (updated.isChecked) await restockPantry(item);
      loadShoppingList();
    } catch (err: any) {
      alert('Erro ao atualizar item: ' + err.message);
    }
  }

  async function restockPantry(item: ShoppingItem) {
    try {
      const pantryItems = await pantryApi.getAll();
      const existing = pantryItems.find(p => p.name.toLowerCase().trim() === item.name.toLowerCase().trim());

      if (existing && existing.id) {
        await pantryApi.update(existing.id, {
          ...existing,
          quantity: existing.quantity + item.quantity,
          price: item.price || existing.price,
          updatedAt: new Date().toISOString()
        });
      } else {
        const newItem: PantryItem = {
          name: item.name,
          quantity: item.quantity,
          unit: item.unit,
          price: item.price,
          profileId: profileId || undefined,
          expirationDate: null
        };
        await pantryApi.create(newItem);
      }
    } catch (err) {
      console.error('Erro ao abastecer dispensa automaticamente:', err);
    }
  }

  function handleDeleteItem(id: string) {
    setConfirmState({
      title: 'Excluir item',
      message: 'Excluir este item da lista?',
      danger: true,
      onConfirm: async () => {
        setConfirmState(null);
        try {
          await shoppingApi.delete(id);
          loadShoppingList();
        } catch (err: any) {
          alert('Erro ao excluir item: ' + err.message);
        }
      },
    });
  }

  function handleClearCompleted() {
    setConfirmState({
      title: 'Limpar itens comprados',
      message: 'Deseja limpar todos os itens comprados da lista?',
      onConfirm: async () => {
        setConfirmState(null);
        try {
          await shoppingApi.clearCompleted();
          loadShoppingList();
        } catch (err: any) {
          alert('Erro ao limpar itens: ' + err.message);
        }
      },
    });
  }

  const activeListItems = items.filter(item => (item.listName || 'Geral') === selectedListName);
  const listNames = Array.from(new Set(['Geral', ...customListNames, ...items.map(item => item.listName || 'Geral')]));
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
          <span className="text-gradient">Lista & Gastos</span>
        </h1>
        <CoShoppersBadge activeCoShoppers={activeCoShoppers} />
      </div>

      {/* Tabs */}
      <div className="tab-bar">
        {(['list', 'purchases', 'expenses'] as const).map((tab) => {
          const labels = { list: '🛒 Lista de Compras', purchases: '🧾 Compras Realizadas', expenses: '📈 Controle de Gastos' };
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

      {/* List selector (hidden on expenses tab) */}
      {activeTab !== 'expenses' && (
        <div className="glass-card flex justify-between items-center" style={{ padding: 'var(--space-sm) var(--space-md)', marginBottom: 'var(--space-md)', gap: 'var(--space-md)', flexWrap: 'wrap' }}>
          <div className="flex items-center gap-sm" style={{ flex: 1 }}>
            <span style={{ fontSize: '0.9rem', fontWeight: '600', color: 'var(--text-secondary)', whiteSpace: 'nowrap' }}>📋 Lista Ativa:</span>
            <button
              onClick={() => setIsListSelectorOpen(true)}
              style={{
                display: 'flex', alignItems: 'center', gap: 6,
                padding: '6px 12px',
                background: 'var(--bg-secondary)',
                border: '1px solid var(--border-color)',
                borderRadius: 'var(--border-radius-md)',
                color: 'var(--text-primary)',
                cursor: 'pointer',
                fontSize: '0.9rem',
                fontWeight: '600',
                flex: 1,
                maxWidth: 220,
                justifyContent: 'space-between',
              }}
            >
              <span style={{ overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }}>{selectedListName}</span>
              <span style={{ fontSize: '0.7rem', color: 'var(--text-secondary)', flexShrink: 0 }}>▼</span>
            </button>
          </div>
          <button className="btn btn-secondary" style={{ padding: '6px 12px', fontSize: '0.8rem' }} onClick={() => setIsNewListModalOpen(true)}>
            🆕 Nova Lista
          </button>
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
          onFinishShoppingFromMode={handleFinishShoppingFromMode}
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

      {/* MODAL: SELETOR DE LISTA */}
      <Modal isOpen={isListSelectorOpen} onClose={() => setIsListSelectorOpen(false)} title="Selecionar Lista" maxWidth={360}>
        <div className="flex flex-col gap-xs">
          {listNames.map(name => (
            <button
              key={name}
              onClick={() => { setSelectedListName(name); setIsListSelectorOpen(false); }}
              style={{
                display: 'flex', alignItems: 'center', justifyContent: 'space-between',
                padding: '12px 16px',
                background: selectedListName === name ? 'rgba(139,92,246,0.12)' : 'var(--bg-secondary)',
                border: `1px solid ${selectedListName === name ? 'var(--accent-primary)' : 'var(--border-color)'}`,
                borderRadius: 'var(--border-radius-md)',
                color: selectedListName === name ? 'var(--accent-primary)' : 'var(--text-primary)',
                cursor: 'pointer',
                fontSize: '0.95rem',
                fontWeight: selectedListName === name ? '700' : '500',
                textAlign: 'left',
              }}
            >
              <span>{name}</span>
              {selectedListName === name && <span style={{ fontSize: '1rem' }}>✓</span>}
            </button>
          ))}
          <button
            className="btn btn-secondary"
            style={{ marginTop: 'var(--space-sm)' }}
            onClick={() => { setIsListSelectorOpen(false); setIsNewListModalOpen(true); }}
          >
            🆕 Nova Lista
          </button>
        </div>
      </Modal>

      {/* MODAL: NOVA LISTA */}
      <Modal isOpen={isNewListModalOpen} onClose={() => setIsNewListModalOpen(false)} title="Criar Nova Lista" maxWidth={400}>
        <div className="flex flex-col gap-sm">
          <div>
            <label className="form-label">Nome da Lista</label>
            <input
              type="text"
              placeholder="Ex: Supermercado, Feira, Farmácia"
              value={newListName}
              onChange={(e) => setNewListName(e.target.value)}
              style={{ width: '100%', padding: '10px', background: 'var(--bg-primary)', border: '1px solid var(--border-color)', borderRadius: 'var(--border-radius-md)', color: 'var(--text-primary)', outline: 'none' }}
              required
            />
          </div>
          <div className="flex gap-md" style={{ marginTop: 'var(--space-sm)' }}>
            <button className="btn btn-secondary" style={{ flex: 1 }} onClick={() => setIsNewListModalOpen(false)}>Cancelar</button>
            <button
              className="btn btn-primary"
              style={{ flex: 1 }}
              onClick={() => {
                if (newListName.trim()) {
                  const nameVal = newListName.trim();
                  if (!customListNames.includes(nameVal)) {
                    setCustomListNames([...customListNames, nameVal]);
                  }
                  setSelectedListName(nameVal);
                  setNewListName('');
                  setIsNewListModalOpen(false);
                }
              }}
            >
              Criar e Ativar
            </button>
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
          <button
            className="btn btn-primary"
            onClick={handleFinishShopping}
            style={{
              width: '100%',
              padding: '14px',
              fontSize: '1rem',
              borderRadius: 'var(--border-radius-lg)',
              boxShadow: 'var(--shadow-glow)',
            }}
          >
            🏁 Finalizar Compras da Lista
          </button>
        </div>
      )}
    </div>
  );
}
