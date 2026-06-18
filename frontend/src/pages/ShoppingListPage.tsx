import { useState, useEffect } from 'react';
import { shoppingApi, pantryApi, recipesApi } from '../services/api';
import { ShoppingItem, PantryItem } from '../types';
import { useSnackbar } from '../context/SnackbarContext';
import { showMessage } from '../utils/showMessage';
import { ConfirmDialog } from '../components/ConfirmDialog';
import { isOnline, getLocalShopping, setLocalShopping } from '../services/offlineSync';
import { sendPresenceNotification } from '../services/signalr';
import { CoShoppersBadge } from '../components/shopping/CoShoppersBadge';
import { ShoppingChecklist } from '../components/shopping/ShoppingChecklist';
import { PurchaseHistory } from '../components/shopping/PurchaseHistory';
import { ExpensesReport } from '../components/shopping/ExpensesReport';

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

  // Co-shopping real-time presence
  const [currentUser, setCurrentUser] = useState<any>(null);
  const [activeCoShoppers, setActiveCoShoppers] = useState<Record<string, { userName: string; timestamp: number }>>({});

  // List management
  const [selectedListName, setSelectedListName] = useState('Geral');
  const [newListName, setNewListName] = useState('');
  const [isNewListModalOpen, setIsNewListModalOpen] = useState(false);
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
      <div style={{ display: 'flex', background: 'var(--bg-secondary)', borderRadius: 'var(--border-radius-lg)', padding: '4px', marginBottom: 'var(--space-md)' }}>
        {(['list', 'purchases', 'expenses'] as const).map((tab) => {
          const labels = { list: '🛒 Lista de Compras', purchases: '🧾 Compras Realizadas', expenses: '📈 Controle de Gastos' };
          return (
            <button
              key={tab}
              className="btn"
              onClick={() => setActiveTab(tab)}
              style={{ flex: 1, background: activeTab === tab ? 'var(--bg-tertiary)' : 'transparent', color: activeTab === tab ? 'var(--accent-primary)' : 'var(--text-secondary)', border: 'none', padding: '8px 12px', fontSize: '0.9rem', borderRadius: 'var(--border-radius-md)', fontWeight: '600', cursor: 'pointer' }}
            >
              {labels[tab]}
            </button>
          );
        })}
      </div>

      {/* List selector (hidden on expenses tab) */}
      {activeTab !== 'expenses' && (
        <div className="glass-card flex justify-between items-center" style={{ padding: 'var(--space-sm) var(--space-md)', marginBottom: 'var(--space-md)', gap: 'var(--space-md)', flexWrap: 'wrap' }}>
          <div className="flex items-center gap-sm" style={{ flex: 1, minWidth: '250px' }}>
            <span style={{ fontSize: '0.9rem', fontWeight: '600', color: 'var(--text-secondary)' }}>📋 Lista Ativa:</span>
            <select
              value={selectedListName}
              onChange={(e) => setSelectedListName(e.target.value)}
              style={{ padding: '6px 10px', background: 'var(--bg-secondary)', border: '1px solid var(--border-color)', borderRadius: 'var(--border-radius-md)', color: 'var(--text-primary)', outline: 'none', cursor: 'pointer', fontSize: '0.9rem', flex: 1, maxWidth: '200px' }}
            >
              {listNames.map(n => <option key={n} value={n}>{n}</option>)}
            </select>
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

      {/* MODAL: NOVA LISTA */}
      {isNewListModalOpen && (
        <div className="modal-overlay" onClick={() => setIsNewListModalOpen(false)}>
          <div className="modal-content" onClick={(e) => e.stopPropagation()} style={{ maxWidth: 400 }}>
            <div className="modal-handle" />
            <h3 style={{ marginBottom: 'var(--space-md)' }}>Criar Nova Lista</h3>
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
          </div>
        </div>
      )}
    </div>
  );
}
