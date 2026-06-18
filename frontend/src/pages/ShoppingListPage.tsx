import { useState, useEffect, useRef } from 'react';
import { shoppingApi, pantryApi, mealPlanApi, recipesApi } from '../services/api';
import { ShoppingItem, PantryItem } from '../types';
import { useSnackbar } from '../context/SnackbarContext';
import { showMessage } from '../utils/showMessage';
import { ConfirmDialog } from '../components/ConfirmDialog';
import { isOnline, getLocalShopping, setLocalShopping } from '../services/offlineSync';
import { sendPresenceNotification } from '../services/signalr';
import { AutocompleteInput } from '../components/AutocompleteInput';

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

  // Co-shopping real-time presence states
  const [currentUser, setCurrentUser] = useState<any>(null);
  const [activeCoShoppers, setActiveCoShoppers] = useState<Record<string, { userName: string, timestamp: number }>>({});

  useEffect(() => {
    try {
      const saved = localStorage.getItem('currentUser');
      if (saved) {
        setCurrentUser(JSON.parse(saved));
      }
    } catch (e) {
      console.error(e);
    }
  }, []);

  useEffect(() => {
    if (!currentUser || !profileId) return;

    // Send initial presence
    sendPresenceNotification(profileId, currentUser.id, currentUser.name || currentUser.email, true);

    // Set up presence ticker every 4 seconds
    const interval = setInterval(() => {
      sendPresenceNotification(profileId, currentUser.id, currentUser.name || currentUser.email, true);
    }, 4000);

    const handlePresence = (e: Event) => {
      const customEvent = e as CustomEvent;
      const { userId, userName, isShoppingPage } = customEvent.detail;
      if (userId === currentUser.id) return; // Ignore own presence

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

    // Clean up old shoppers (e.g. inactive for > 10 seconds)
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
  
  const [selectedTag, setSelectedTag] = useState('');
  const [allTags, setAllTags] = useState<string[]>([]);

  // Multiple Shopping Lists State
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

  useEffect(() => {
    localStorage.setItem('customListNames', JSON.stringify(customListNames));
  }, [customListNames]);

  const listNames = Array.from(new Set(['Geral', ...customListNames, ...items.map(item => item.listName || 'Geral')]));

  // Modal State
  const [isModalOpen, setIsModalOpen] = useState(false);
  const [name, setName] = useState('');
  const [quantity, setQuantity] = useState('1');
  const [unit, setUnit] = useState('un'); // trava em 'un' como default
  const [price, setPrice] = useState('');
  const [tagsInput, setTagsInput] = useState('geral');
  const [lastPriceHint, setLastPriceHint] = useState<number | null>(null);
  const [showFinancialDetails, setShowFinancialDetails] = useState(false);
  const nameInputRef = useRef<HTMLInputElement>(null);

  // NFC-e Scanner State
  const [isNfceModalOpen, setIsNfceModalOpen] = useState(false);
  const [nfceItems, setNfceItems] = useState<any[]>([]);
  const [nfceTotal, setNfceTotal] = useState(0);
  const [isNfceLoading, setIsNfceLoading] = useState(false);
  const [selectedNfceItems, setSelectedNfceItems] = useState<Record<number, boolean>>({});
  
  // Custom states for date and editing
  const [purchaseDate, setPurchaseDate] = useState(() => new Date().toISOString().split('T')[0]);
  const [editingHistoryItemId, setEditingHistoryItemId] = useState<string | null>(null);
  const [editHistoryName, setEditHistoryName] = useState('');
  const [editHistoryQuantity, setEditHistoryQuantity] = useState('');
  const [editHistoryUnit, setEditHistoryUnit] = useState('');
  const [editHistoryPrice, setEditHistoryPrice] = useState('');

  function closeNfceModal() {
    setIsNfceModalOpen(false);
    setNfceItems([]);
    setNfceTotal(0);
    setPurchaseDate(new Date().toISOString().split('T')[0]);
  }



  // Import State
  const [isImportModalOpen, setIsImportModalOpen] = useState(false);
  const [importDate, setImportDate] = useState(() => {
    const today = new Date();
    const day = today.getDay();
    const diff = today.getDate() - day;
    const start = new Date(today.setDate(diff));
    return start.toISOString().split('T')[0];
  });
  const [importing, setImporting] = useState(false);

  // Expenses State
  const [fromDate, setFromDate] = useState(() => {
    const today = new Date();
    const startOfMonth = new Date(today.getFullYear(), today.getMonth(), 1);
    return startOfMonth.toISOString().split('T')[0];
  });
  const [toDate, setToDate] = useState(() => {
    return new Date().toISOString().split('T')[0];
  });
  const [expensesData, setExpensesData] = useState<{ totalSpent: number, items: ShoppingItem[] }>({ totalSpent: 0, items: [] });
  const [loadingExpenses, setLoadingExpenses] = useState(false);

  // Inline Price Edits
  const [editingPriceId, setEditingPriceId] = useState<string | null>(null);
  const [tempPrice, setTempPrice] = useState('');

  // OCR State
  const [ocrLoading, setOcrLoading] = useState(false);

  useEffect(() => {
    loadShoppingList();
    const handleSync = () => {
      loadShoppingList();
    };
    window.addEventListener('shopping-sync-updated', handleSync);
    return () => {
      window.removeEventListener('shopping-sync-updated', handleSync);
    };
  }, [profileId]);

  useEffect(() => {
    if (activeTab === 'expenses') {
      loadExpensesReport();
    }
  }, [activeTab, fromDate, toDate, profileId]);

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
      data.forEach(item => {
        item.tags?.forEach(t => tags.add(t));
      });

      try {
        const recipes = isOnline() ? await recipesApi.getAll() : [];
        recipes.forEach(r => {
          r.tags?.forEach(t => tags.add(t));
        });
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

  async function loadExpensesReport() {
    setLoadingExpenses(true);
    try {
      const data = await shoppingApi.getExpenses(fromDate, toDate);
      setExpensesData(data || { totalSpent: 0, items: [] });
    } catch (err) {
      console.error('Erro ao carregar relatório de gastos:', err);
    }
    setLoadingExpenses(false);
  }

  async function handleNameBlur() {
    if (!name.trim()) return;
    try {
      const priceVal = await shoppingApi.getLastPrice(name);
      if (priceVal !== null && priceVal > 0) {
        setLastPriceHint(priceVal);
      } else {
        setLastPriceHint(null);
      }
    } catch {
      setLastPriceHint(null);
    }
  }

  async function handleAddItem(e: React.FormEvent) {
    e.preventDefault();
    if (!name.trim()) return;

    const payload: ShoppingItem = {
      name: name.trim().toLowerCase(),
      quantity: parseFloat(String(quantity).replace(',', '.')) || 1,
      unit,
      price: price ? parseFloat(String(price).replace(',', '.')) : null,
      isChecked: false,
      tags: tagsInput ? tagsInput.split(',').map(t => t.trim().toLowerCase()).filter(Boolean) : ['geral'],
      profileId: profileId || undefined,
      listName: selectedListName
    };

    try {
      await shoppingApi.create(payload);
      alert('Item adicionado com sucesso!');
      
      setName('');
      setQuantity('1');
      setUnit('un');
      setPrice('');
      setLastPriceHint(null);
      setShowFinancialDetails(false);

      setTimeout(() => {
        nameInputRef.current?.focus();
      }, 50);

      loadShoppingList();
    } catch (err: any) {
      alert('Erro ao salvar item: ' + err.message);
    }
  }

  async function handleToggleCheck(item: ShoppingItem) {
    if (!item.id) return;
    const nextChecked = !item.isChecked;
    const updated = {
      ...item,
      isChecked: nextChecked
    };

    try {
      await shoppingApi.update(item.id, updated);
      
      if (nextChecked) {
        await restockPantry(item);
      }

      loadShoppingList();
      if (activeTab === 'expenses') loadExpensesReport();
    } catch (err: any) {
      alert('Erro ao atualizar item: ' + err.message);
    }
  }

  async function restockPantry(item: ShoppingItem) {
    try {
      const pantryItems = await pantryApi.getAll();
      const existing = pantryItems.find(p => p.name.toLowerCase().trim() === item.name.toLowerCase().trim());

      if (existing && existing.id) {
        const updated = {
          ...existing,
          quantity: existing.quantity + item.quantity,
          price: item.price || existing.price,
          updatedAt: new Date().toISOString()
        };
        await pantryApi.update(existing.id, updated);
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

  async function handleSaveInlinePrice(item: ShoppingItem) {
    if (!tempPrice || !item.id) return;
    const priceVal = parseFloat(String(tempPrice).replace(',', '.'));
    if (isNaN(priceVal)) return;

    try {
      const updated = { ...item, price: priceVal };
      await shoppingApi.update(item.id, updated);
      setEditingPriceId(null);
      setTempPrice('');
      loadShoppingList();
      if (activeTab === 'expenses') loadExpensesReport();
    } catch (err: any) {
      alert('Erro ao atualizar preço: ' + err.message);
    }
  }


  const matchPantryItem = (parsedName: string, pantryList: PantryItem[]) => {
    if (!parsedName || !pantryList) return null;
    const cleanParsed = parsedName.toLowerCase().trim();
    
    let match = pantryList.find(p => p.name.toLowerCase().trim() === cleanParsed);
    if (match) return match;
    
    match = pantryList.find(p => {
      if (!p.matchPatterns) return false;
      return p.matchPatterns.some(pat => {
        const cleanPat = pat.toLowerCase().trim();
        if (!cleanPat) return false;
        return cleanParsed.includes(cleanPat) || cleanPat.includes(cleanParsed);
      });
    });
    if (match) return match;
    
    match = pantryList.find(p => {
      const cleanPantryName = p.name.toLowerCase().trim();
      return cleanParsed.includes(cleanPantryName) || cleanPantryName.includes(cleanParsed);
    });
    
    return match;
  };

  async function handleConfirmNfceImport() {
    const itemsToImport = nfceItems.filter((_, idx) => selectedNfceItems[idx]);
    if (itemsToImport.length === 0) {
      alert('Selecione pelo menos um item para importar.');
      return;
    }

    setIsNfceLoading(true);
    try {
      const currentPantry = await pantryApi.getAll();
      const importDateTime = new Date(purchaseDate + 'T12:00:00Z').toISOString();

      for (const item of itemsToImport) {
        const parsedQty = parseFloat(String(item.quantity).replace(',', '.')) || 0;
        const parsedPrice = item.price ? parseFloat(String(item.price).replace(',', '.')) : 0;

        const existing = currentPantry.find(p => p.name.toLowerCase().trim() === item.name.toLowerCase().trim());
        if (existing && existing.id) {
          const updated = {
            ...existing,
            quantity: existing.quantity + parsedQty,
            price: parsedPrice || existing.price,
            updatedAt: new Date().toISOString()
          };
          await pantryApi.update(existing.id, updated);
        } else {
          const newItem: PantryItem = {
            name: item.name,
            quantity: parsedQty,
            unit: item.unit,
            price: parsedPrice || null,
            profileId: profileId || undefined,
            expirationDate: null
          };
          await pantryApi.create(newItem);
        }

        const shoppingPayload: ShoppingItem = {
          name: item.name.toLowerCase(),
          quantity: parsedQty,
          unit: item.unit,
          price: parsedPrice || null,
          isChecked: true,
          checkedAt: importDateTime,
          tags: item.tags?.length > 0 ? item.tags : ['geral'],
          profileId: profileId || undefined,
          listName: selectedListName
        };
        await shoppingApi.create(shoppingPayload);
      }

      alert('Itens adicionados à dispensa com sucesso e despesas salvas!');
      closeNfceModal();
      loadShoppingList();
      if (activeTab === 'expenses') loadExpensesReport();
    } catch (err: any) {
      alert('Erro ao importar itens da nota: ' + err.message);
    }
    setIsNfceLoading(false);
  }

  async function handleImportFromMealPlan() {
    setImporting(true);
    try {
      const shoppingListRaw = await mealPlanApi.getShoppingList(importDate);
      if (!shoppingListRaw || shoppingListRaw.length === 0) {
        alert('Nenhum ingrediente em falta no planejamento desta semana!');
        setImporting(false);
        setIsImportModalOpen(false);
        return;
      }

      const itemsToCreate = shoppingListRaw.map(x => ({
        name: x.name,
        quantity: x.needed,
        unit: x.unit,
        price: x.estimatedCost > 0 ? (x.estimatedCost / x.needed) : null,
        isChecked: false,
        tags: ['alimentação', 'planejado'],
        profileId: profileId || undefined,
        listName: selectedListName
      }));

      await shoppingApi.createBatch(itemsToCreate);
      setIsImportModalOpen(false);
      loadShoppingList();
      alert('Lista de compras semanal importada com sucesso!');
    } catch (err: any) {
      alert('Erro ao importar lista de compras: ' + err.message);
    }
    setImporting(false);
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
          if (activeTab === 'expenses') loadExpensesReport();
        } catch (err: any) {
          alert('Erro ao limpar itens: ' + err.message);
        }
      },
    });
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
          if (activeTab === 'expenses') loadExpensesReport();
        } catch (err: any) {
          alert('Erro ao excluir item: ' + err.message);
        }
      },
    });
  }

  async function handleSaveHistoryEdit(item: ShoppingItem) {
    if (!editHistoryName.trim() || !item.id) return;
    const qty = parseFloat(String(editHistoryQuantity).replace(',', '.')) || 1;
    const priceVal = editHistoryPrice ? parseFloat(String(editHistoryPrice).replace(',', '.')) : null;

    try {
      const updated = {
        ...item,
        name: editHistoryName.trim().toLowerCase(),
        quantity: qty,
        unit: editHistoryUnit,
        price: priceVal
      };
      await shoppingApi.update(item.id, updated);
      setEditingHistoryItemId(null);
      loadShoppingList();
      if (activeTab === 'expenses') loadExpensesReport();
    } catch (err: any) {
      alert('Erro ao editar item: ' + err.message);
    }
  }

  async function handleOcrUpload(e: React.ChangeEvent<HTMLInputElement>) {
    const file = e.target.files?.[0];
    if (!file) return;

    setOcrLoading(true);
    try {
      const result = await shoppingApi.parseReceiptOcr(file);
      if (result.success && result.items?.length > 0) {
        let itemsList = result.items || [];
        try {
          const pantryItems = await pantryApi.getAll();
          itemsList = itemsList.map((it: any) => {
            const matched = matchPantryItem(it.name, pantryItems);
            if (matched) {
              return {
                ...it,
                originalName: it.name,
                name: matched.name,
                unit: matched.unit || it.unit,
                mappedFrom: matched.name
              };
            }
            return it;
          });
        } catch (e) {
          console.error("Erro ao cruzar com a dispensa:", e);
        }

        setNfceItems(itemsList);
        setNfceTotal(result.total || 0);
        
        const checks: Record<number, boolean> = {};
        itemsList.forEach((_: any, idx: number) => {
          checks[idx] = true;
        });
        setSelectedNfceItems(checks);
      } else {
        alert('Não foi possível extrair itens deste cupom.');
      }
    } catch (err: any) {
      alert('Erro ao processar cupom fiscal por OCR: ' + err.message);
    }
    setOcrLoading(false);
  }

  const pendingItems = items.filter(item => !item.isChecked && (item.listName || 'Geral') === selectedListName);
  const filteredItems = pendingItems.filter(item => {
    if (!selectedTag) return true;
    return item.tags?.includes(selectedTag);
  });

  const groupedPurchases: Record<string, ShoppingItem[]> = {};
  items.filter(item => item.isChecked && (item.listName || 'Geral') === selectedListName).forEach(item => {
    const dateStr = item.checkedAt ? new Date(item.checkedAt).toLocaleDateString('pt-BR') : new Date(item.createdAt!).toLocaleDateString('pt-BR');
    if (!groupedPurchases[dateStr]) {
      groupedPurchases[dateStr] = [];
    }
    groupedPurchases[dateStr].push(item);
  });

  const expensesByTag: Record<string, number> = {};
  expensesData.items?.forEach(item => {
    const tag = item.tags?.[0] || 'geral';
    expensesByTag[tag] = (expensesByTag[tag] || 0) + (item.price || 0);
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
        {Object.keys(activeCoShoppers).length > 0 && (
          <div style={{ display: 'flex', alignItems: 'center', gap: '8px', background: 'var(--bg-secondary)', padding: '6px 12px', borderRadius: '20px', border: 'var(--glass-border)' }}>
            <span style={{ fontSize: '0.75rem', color: 'var(--text-secondary)' }}>👥 Compras conjuntas:</span>
            <div style={{ display: 'flex', gap: '-6px' }}>
              {Object.entries(activeCoShoppers).map(([uid, shopper]) => (
                <div
                  key={uid}
                  title={shopper.userName}
                  style={{
                    width: '26px',
                    height: '26px',
                    borderRadius: '50%',
                    background: 'linear-gradient(135deg, #a78bfa, #7c3aed)',
                    color: '#ffffff',
                    display: 'flex',
                    alignItems: 'center',
                    justifyContent: 'center',
                    fontSize: '0.75rem',
                    fontWeight: 'bold',
                    border: '2px solid var(--bg-primary)',
                    boxShadow: 'var(--shadow-sm)',
                    marginLeft: '-6px'
                  }}
                >
                  {shopper.userName.substring(0, 2).toUpperCase()}
                </div>
              ))}
            </div>
          </div>
        )}
      </div>

      {/* Tabs */}
      <div style={{ display: 'flex', background: 'var(--bg-secondary)', borderRadius: 'var(--border-radius-lg)', padding: '4px', marginBottom: 'var(--space-md)' }}>
        <button
          className="btn"
          onClick={() => setActiveTab('list')}
          style={{ flex: 1, background: activeTab === 'list' ? 'var(--bg-tertiary)' : 'transparent', color: activeTab === 'list' ? 'var(--accent-primary)' : 'var(--text-secondary)', border: 'none', padding: '8px 12px', fontSize: '0.9rem', borderRadius: 'var(--border-radius-md)', fontWeight: '600', cursor: 'pointer' }}
        >
          🛒 Lista de Compras
        </button>
        <button
          className="btn"
          onClick={() => setActiveTab('purchases')}
          style={{ flex: 1, background: activeTab === 'purchases' ? 'var(--bg-tertiary)' : 'transparent', color: activeTab === 'purchases' ? 'var(--accent-primary)' : 'var(--text-secondary)', border: 'none', padding: '8px 12px', fontSize: '0.9rem', borderRadius: 'var(--border-radius-md)', fontWeight: '600', cursor: 'pointer' }}
        >
          🧾 Compras Realizadas
        </button>
        <button
          className="btn"
          onClick={() => setActiveTab('expenses')}
          style={{ flex: 1, background: activeTab === 'expenses' ? 'var(--bg-tertiary)' : 'transparent', color: activeTab === 'expenses' ? 'var(--accent-primary)' : 'var(--text-secondary)', border: 'none', padding: '8px 12px', fontSize: '0.9rem', borderRadius: 'var(--border-radius-md)', fontWeight: '600', cursor: 'pointer' }}
        >
          📈 Controle de Gastos
        </button>
      </div>

      {activeTab !== 'expenses' && (
        <div className="glass-card flex justify-between items-center" style={{ padding: 'var(--space-sm) var(--space-md)', marginBottom: 'var(--space-md)', gap: 'var(--space-md)', flexWrap: 'wrap' }}>
          <div className="flex items-center gap-sm" style={{ flex: 1, minWidth: '250px' }}>
            <span style={{ fontSize: '0.9rem', fontWeight: '600', color: 'var(--text-secondary)' }}>📋 Lista Ativa:</span>
            <select
              value={selectedListName}
              onChange={(e) => setSelectedListName(e.target.value)}
              style={{ padding: '6px 10px', background: 'var(--bg-secondary)', border: '1px solid var(--border-color)', borderRadius: 'var(--border-radius-md)', color: 'var(--text-primary)', outline: 'none', cursor: 'pointer', fontSize: '0.9rem', flex: 1, maxWidth: '200px' }}
            >
              {listNames.map(name => (
                <option key={name} value={name}>{name}</option>
              ))}
            </select>
          </div>
          <div className="flex gap-xs">
            <button
              className="btn btn-secondary"
              style={{ padding: '6px 12px', fontSize: '0.8rem' }}
              onClick={() => setIsNewListModalOpen(true)}
            >
              🆕 Nova Lista
            </button>
          </div>
        </div>
      )}

      {activeTab === 'list' && (
        // === ABA: LISTA DE COMPRAS (CHECKLIST PENDENTE) ===
        <div>
          <div className="flex justify-between items-center" style={{ marginBottom: 'var(--space-md)', flexWrap: 'wrap', gap: 'var(--space-sm)' }}>
            <div className="flex gap-xs" style={{ overflowX: 'auto', paddingBottom: 4, maxWidth: '100%', scrollbarWidth: 'none' }}>
              <button
                className={`tag ${!selectedTag ? 'tag-category' : ''}`}
                style={{ padding: '4px 10px', fontSize: '0.75rem', cursor: 'pointer' }}
                onClick={() => setSelectedTag('')}
              >
                Todas
              </button>
              {allTags.map(tag => (
                <button
                   key={tag}
                   className={`tag ${selectedTag === tag ? 'tag-category' : ''}`}
                   style={{ padding: '4px 10px', fontSize: '0.75rem', cursor: 'pointer' }}
                   onClick={() => setSelectedTag(tag)}
                >
                  {tag}
                </button>
              ))}
            </div>
            
            <div className="flex gap-xs">
              <button className="btn btn-secondary" style={{ padding: '6px 12px', fontSize: '0.8rem' }} onClick={() => setIsImportModalOpen(true)}>
                📅 Importar da Semana
              </button>
              <button className="btn btn-primary" style={{ padding: '6px 12px', fontSize: '0.8rem' }} onClick={() => setIsModalOpen(true)}>
                ＋ Novo Item
              </button>
            </div>
          </div>

          {loading ? (
            <div className="skeleton" style={{ height: 300, width: '100%' }} />
          ) : filteredItems.length > 0 ? (
            <div className="flex flex-col gap-sm">
              {filteredItems.map(item => (
                <div
                  key={item.id}
                  className="glass-card flex justify-between items-center"
                  style={{
                    padding: 'var(--space-sm) var(--space-md)',
                    borderLeft: '4px solid var(--accent-primary)',
                    transition: 'all 0.2s ease'
                  }}
                >
                  <div className="flex items-center gap-md" style={{ flex: 1 }}>
                    <input
                      type="checkbox"
                      checked={item.isChecked}
                      onChange={() => handleToggleCheck(item)}
                      style={{ transform: 'scale(1.2)', cursor: 'pointer' }}
                    />
                    <div>
                      <span style={{ fontWeight: '600', textTransform: 'capitalize' }}>{item.name}</span>
                      <span style={{ marginLeft: 8, color: 'var(--text-secondary)', fontSize: '0.9rem' }}>
                        ({item.quantity} {item.unit})
                      </span>
                      {item.tags?.length > 0 && (
                        <div style={{ display: 'flex', gap: 4, marginTop: 4 }}>
                          {item.tags.map(t => (
                            <span key={t} style={{ fontSize: '0.7rem', background: 'var(--bg-secondary)', padding: '2px 6px', borderRadius: 4, color: 'var(--text-secondary)' }}>
                              #{t}
                            </span>
                          ))}
                        </div>
                      )}
                    </div>
                  </div>

                  <div className="flex items-center gap-md">
                    {item.price !== null && item.price !== undefined ? (
                      <span style={{ fontWeight: 'bold', color: 'var(--accent-success)' }}>
                        R$ {item.price.toFixed(2).replace('.', ',')}
                      </span>
                    ) : (
                      <span style={{ fontStyle: 'italic', fontSize: '0.8rem', color: 'var(--text-secondary)' }}>
                        Pagar depois
                      </span>
                    )}

                    <button className="btn btn-danger" style={{ padding: '6px 10px', minWidth: 0 }} onClick={() => handleDeleteItem(item.id!)}>✕</button>
                  </div>
                </div>
              ))}
            </div>
          ) : (
            <div className="empty-state">
              <div className="empty-state-icon">🛒</div>
              <p>Sua lista de compras está vazia! Adicione novos itens acima ou importe do planejador semanal.</p>
            </div>
          )}
        </div>
      )}

      {activeTab === 'purchases' && (
        // === ABA: COMPRAS REALIZADAS (HISTÓRICO E NOTAS) ===
        <div>
          <div className="flex justify-between items-center" style={{ marginBottom: 'var(--space-md)' }}>
            <h3 style={{ margin: 0 }}>Histórico de Compras</h3>
            <button className="btn btn-primary" onClick={() => { setIsNfceModalOpen(true); setNfceItems([]); setNfceTotal(0); }}>
              📸 Registrar Compra (Foto/Nota)
            </button>
          </div>

          {Object.keys(groupedPurchases).length > 0 ? (
            <div className="flex flex-col gap-md">
              {Object.entries(groupedPurchases).map(([dateStr, itemsList]) => {
                const dayTotal = itemsList.reduce((sum, item) => sum + ((item.price || 0) * (item.quantity || 1)), 0);
                return (
                  <div key={dateStr} className="glass-card" style={{ padding: 'var(--space-md)' }}>
                    <div className="flex justify-between items-center" style={{ borderBottom: '1px solid rgba(255, 255, 255, 0.05)', paddingBottom: 8, marginBottom: 8 }}>
                      <span style={{ fontWeight: 'bold', fontSize: '1.05rem' }}>📅 {dateStr}</span>
                      <span style={{ color: 'var(--accent-success)', fontWeight: 'bold', fontSize: '1.05rem' }}>Total: R$ {dayTotal.toFixed(2).replace('.', ',')}</span>
                    </div>

                    <div className="flex flex-col gap-sm">
                      {itemsList.map(item => (
                        <div key={item.id} className="flex justify-between items-center" style={{ padding: '6px 0', borderBottom: '1px solid rgba(255,255,255,0.02)' }}>
                          {editingHistoryItemId === item.id ? (
                            <div className="flex flex-col gap-xs" style={{ width: '100%', background: 'var(--bg-secondary)', padding: '8px', borderRadius: 'var(--border-radius-sm)' }}>
                              <div className="grid grid-2" style={{ gap: '6px' }}>
                                <input
                                  type="text"
                                  value={editHistoryName}
                                  onChange={e => setEditHistoryName(e.target.value)}
                                  placeholder="Nome"
                                  style={{ padding: '6px', fontSize: '0.85rem' }}
                                />
                                <input
                                  type="text"
                                  value={editHistoryPrice}
                                  onChange={e => setEditHistoryPrice(e.target.value)}
                                  placeholder="Preço R$"
                                  style={{ padding: '6px', fontSize: '0.85rem' }}
                                />
                              </div>
                              <div className="grid grid-2" style={{ gap: '6px' }}>
                                <input
                                  type="text"
                                  value={editHistoryQuantity}
                                  onChange={e => setEditHistoryQuantity(e.target.value)}
                                  placeholder="Qtd"
                                  style={{ padding: '6px', fontSize: '0.85rem' }}
                                />
                                <input
                                  type="text"
                                  value={editHistoryUnit}
                                  onChange={e => setEditHistoryUnit(e.target.value)}
                                  placeholder="Unidade"
                                  style={{ padding: '6px', fontSize: '0.85rem' }}
                                />
                              </div>
                              <div className="flex gap-xs" style={{ marginTop: 6 }}>
                                <button className="btn btn-primary" style={{ padding: '4px 8px', fontSize: '0.8rem' }} onClick={() => handleSaveHistoryEdit(item)}>Salvar</button>
                                <button className="btn btn-secondary" style={{ padding: '4px 8px', fontSize: '0.8rem' }} onClick={() => setEditingHistoryItemId(null)}>Cancelar</button>
                              </div>
                            </div>
                          ) : (
                            <>
                              <div>
                                <span style={{ textTransform: 'capitalize', fontWeight: '500' }}>{item.name}</span>
                                <span style={{ color: 'var(--text-secondary)', marginLeft: 6 }}>({item.quantity} {item.unit})</span>
                              </div>
                              <div className="flex items-center gap-sm">
                                <span style={{ color: 'var(--accent-success)', fontWeight: 'bold' }}>
                                  R$ {((item.price || 0) * (item.quantity || 1)).toFixed(2).replace('.', ',')}
                                  <span style={{ fontSize: '0.75rem', color: 'var(--text-secondary)', fontWeight: 'normal', marginLeft: 4 }}>
                                    (R$ {(item.price || 0).toFixed(2).replace('.', ',')}/un)
                                  </span>
                                </span>
                                <button
                                  className="btn btn-secondary"
                                  style={{ padding: '4px 8px', fontSize: '0.75rem' }}
                                  onClick={() => {
                                    setEditingHistoryItemId(item.id!);
                                    setEditHistoryName(item.name);
                                    setEditHistoryQuantity(String(item.quantity));
                                    setEditHistoryUnit(item.unit);
                                    setEditHistoryPrice(String(item.price || ''));
                                  }}
                                >
                                  ✏️
                                </button>
                                <button
                                  className="btn btn-danger"
                                  style={{ padding: '4px 8px', fontSize: '0.75rem', minWidth: 0 }}
                                  onClick={() => handleDeleteItem(item.id!)}
                                >
                                  ✕
                                </button>
                              </div>
                            </>
                          )}
                        </div>
                      ))}
                    </div>
                  </div>
                );
              })}
            </div>
          ) : (
            <div className="empty-state">
              <div className="empty-state-icon">🧾</div>
              <p>Nenhuma compra registrada no histórico. Use o botão acima para registrar uma nova compra por imagem ou nota fiscal!</p>
            </div>
          )}
        </div>
      )}

      {activeTab === 'expenses' && (
        // === ABA: CONTROLE DE GASTOS ===
        <div className="flex flex-col gap-lg">
          <div className="glass-card" style={{ padding: 'var(--space-md)' }}>
            <h3 style={{ marginBottom: 'var(--space-md)' }}>Filtro de Período</h3>
            <div className="grid grid-2" style={{ gap: 'var(--space-md)', alignItems: 'end' }}>
              <div>
                <label className="form-label">Data de Início</label>
                <input type="date" value={fromDate} onChange={(e) => setFromDate(e.target.value)} />
              </div>
              <div>
                <label className="form-label">Data de Término</label>
                <input type="date" value={toDate} onChange={(e) => setToDate(e.target.value)} />
              </div>
            </div>
          </div>

          {loadingExpenses ? (
            <div className="skeleton" style={{ height: 200, width: '100%' }} />
          ) : (
            <div className="grid grid-3" style={{ gap: 'var(--space-lg)', alignItems: 'start' }}>
              
              <div className="flex flex-col gap-md">
                <div className="glass-card" style={{ padding: 'var(--space-lg)', textAlign: 'center', background: 'linear-gradient(135deg, rgba(16,185,129,0.1) 0%, rgba(5,150,105,0.05) 100%)', border: '1px solid rgba(16,185,129,0.2)' }}>
                  <h4 style={{ margin: 0, color: 'var(--text-secondary)' }}>Total Pago no Período</h4>
                  <h1 style={{ color: 'var(--accent-success)', fontSize: '3rem', margin: '15px 0 5px 0', fontFamily: 'monospace' }}>
                    R$ {expensesData.totalSpent.toFixed(2).replace('.', ',')}
                  </h1>
                  <span style={{ fontSize: '0.85rem', color: 'var(--text-secondary)' }}>
                    Comprados: {expensesData.items?.length || 0} itens
                  </span>
                </div>
              </div>

              <div className="glass-card" style={{ gridColumn: 'span 2', padding: 'var(--space-lg)' }}>
                <h3 style={{ marginBottom: 'var(--space-md)' }}>Gastos por Categoria</h3>
                
                {Object.keys(expensesByTag).length > 0 ? (
                  <div className="flex flex-col gap-md" style={{ marginBottom: 'var(--space-lg)' }}>
                    {Object.entries(expensesByTag).map(([tag, total]) => {
                      const percentage = expensesData.totalSpent > 0 ? (total / expensesData.totalSpent) * 100 : 0;
                      return (
                        <div key={tag}>
                          <div className="flex justify-between" style={{ fontSize: '0.9rem', marginBottom: 4 }}>
                            <span style={{ textTransform: 'capitalize', fontWeight: '600' }}>#{tag}</span>
                            <span style={{ fontWeight: 'bold' }}>R$ {total.toFixed(2).replace('.', ',')} ({percentage.toFixed(0)}%)</span>
                          </div>
                          <div style={{ height: 8, background: 'var(--bg-secondary)', borderRadius: 4, overflow: 'hidden' }}>
                            <div style={{ height: '100%', background: 'var(--accent-success)', width: `${percentage}%`, borderRadius: 4 }} />
                          </div>
                        </div>
                      );
                    })}
                  </div>
                ) : (
                  <p style={{ fontSize: '0.9rem', color: 'var(--text-secondary)', fontStyle: 'italic', marginBottom: 'var(--space-lg)' }}>
                    Nenhum gasto com tag no período selecionado.
                  </p>
                )}

                <h3 style={{ marginBottom: 'var(--space-sm)' }}>Histórico de Compras</h3>
                {expensesData.items?.length > 0 ? (
                  <div style={{ maxHeight: 300, overflowY: 'auto', paddingRight: 6 }}>
                    {expensesData.items.map(item => (
                      <div
                        key={item.id}
                        className="flex justify-between items-center"
                        style={{
                          padding: '12px 16px',
                          background: 'rgba(255, 255, 255, 0.02)',
                          borderRadius: 'var(--border-radius-md)',
                          marginBottom: '8px',
                          border: '1px solid rgba(255, 255, 255, 0.04)',
                          fontSize: '0.9rem',
                          transition: 'background 0.2s ease'
                        }}
                      >
                        <div>
                          <strong style={{ textTransform: 'capitalize' }}>{item.name}</strong>
                          <span style={{ color: 'var(--text-secondary)', marginLeft: 6 }}>({item.quantity} {item.unit})</span>
                          <div style={{ fontSize: '0.75rem', color: 'var(--text-secondary)', marginTop: 2 }}>
                            Pago em: {item.checkedAt ? new Date(item.checkedAt).toLocaleDateString() : ''}
                          </div>
                        </div>
                        <span style={{ color: 'var(--accent-success)', fontWeight: '700' }}>
                          R$ {((item.price || 0) * (item.quantity || 1)).toFixed(2).replace('.', ',')}
                        </span>
                      </div>
                    ))}
                  </div>
                ) : (
                  <span style={{ fontSize: '0.9rem', color: 'var(--text-secondary)', fontStyle: 'italic' }}>
                    Nenhuma compra finalizada neste período.
                  </span>
                )}
              </div>

            </div>
          )}
        </div>
      )}

      {/* MODAL: NOVO ITEM */}
      {isModalOpen && (
        <div className="modal-overlay" onClick={() => setIsModalOpen(false)}>
          <div className="modal-content" onClick={(e) => e.stopPropagation()} style={{ maxWidth: 450 }}>
            <div className="modal-handle" />
            <h3 style={{ marginBottom: 'var(--space-md)' }}>＋ Novo Item de Compra</h3>

            <form onSubmit={handleAddItem} className="flex flex-col gap-sm">
              <div>
                <label className="form-label">Nome do Item</label>
                <AutocompleteInput
                  value={name}
                  onChange={setName}
                  onSelectSuggestion={(selectedName, predictedUnit) => {
                    setName(selectedName);
                    if (predictedUnit) {
                      setUnit(predictedUnit);
                    }
                  }}
                  placeholder="Ex: banana"
                  context="shopping"
                  required
                />
                {lastPriceHint !== null && (
                  <span style={{ fontSize: '0.75rem', color: 'var(--accent-success)', marginTop: 2, display: 'block' }}>
                    💡 Último preço pago sugerido: R$ {lastPriceHint.toFixed(2).replace('.', ',')}
                  </span>
                )}
              </div>

              <div className="grid grid-2" style={{ gap: 'var(--space-sm)' }}>
                <div>
                  <label className="form-label">Quantidade</label>
                  <input
                    type="text"
                    inputMode="decimal"
                    value={quantity}
                    onChange={(e) => setQuantity(e.target.value)}
                    required
                  />
                </div>
                <div>
                  <label className="form-label">Unidade</label>
                  <select value={unit} onChange={(e) => setUnit(e.target.value)}>
                    <option value="un">un (unidade)</option>
                    <option value="g">g</option>
                    <option value="ml">ml</option>
                    <option value="kg">kg (quilograma)</option>
                    <option value="L">L (litro)</option>
                    <option value="colher de sopa">colher(es) de sopa</option>
                    <option value="xícara">xícara(s)</option>
                  </select>
                </div>
              </div>

              {/* Botões de atalho de unidade para Fricção Zero */}
              <div style={{ display: 'flex', gap: 6, marginTop: -4 }}>
                {['un', 'g', 'ml'].map(u => (
                  <button
                    key={u}
                    type="button"
                    onClick={() => setUnit(u)}
                    style={{
                      padding: '4px 10px',
                      fontSize: '0.75rem',
                      borderRadius: 12,
                      background: unit === u ? 'var(--accent-primary)' : 'var(--bg-secondary)',
                      color: unit === u ? '#fff' : 'var(--text-secondary)',
                      border: '1px solid var(--border-color)',
                      cursor: 'pointer'
                    }}
                  >
                    {u}
                  </button>
                ))}
              </div>

              <div>
                <label className="form-label">Corredor / Categoria</label>
                <div style={{ display: 'flex', flexWrap: 'wrap', gap: 6, marginTop: 4 }}>
                  {['Hortifruti', 'Açougue', 'Laticínios', 'Limpeza', 'Mercearia', 'Padaria', 'Outros'].map(corridor => {
                    const isSelected = tagsInput.toLowerCase() === corridor.toLowerCase();
                    return (
                      <span
                        key={corridor}
                        onClick={() => setTagsInput(corridor.toLowerCase())}
                        style={{
                          fontSize: '0.75rem',
                          padding: '4px 10px',
                          borderRadius: 12,
                          background: isSelected ? 'var(--accent-primary)' : 'var(--bg-secondary)',
                          color: isSelected ? '#fff' : 'var(--text-secondary)',
                          cursor: 'pointer',
                          border: isSelected ? '1px solid var(--accent-primary)' : '1px solid var(--border-color)',
                          transition: 'all 0.2s'
                        }}
                      >
                        {corridor} {isSelected ? '✓' : ''}
                      </span>
                    );
                  })}
                </div>
              </div>

              {/* Ocultar preço pago por padrão */}
              <div>
                <button
                  type="button"
                  onClick={() => setShowFinancialDetails(!showFinancialDetails)}
                  style={{
                    background: 'none',
                    border: 'none',
                    color: 'var(--accent-primary)',
                    fontSize: '0.85rem',
                    cursor: 'pointer',
                    padding: '4px 0',
                    fontWeight: '600',
                    display: 'flex',
                    alignItems: 'center',
                    gap: 4
                  }}
                >
                  {showFinancialDetails ? '− Ocultar Detalhes Financeiros' : '＋ Adicionar Detalhes Financeiros'}
                </button>
                {showFinancialDetails && (
                  <div style={{ marginTop: 8 }}>
                    <label className="form-label">Preço Pago (Opcional - R$)</label>
                    <input
                      type="text"
                      inputMode="decimal"
                      placeholder="Ex: 5,50"
                      value={price}
                      onChange={(e) => setPrice(e.target.value)}
                      style={{ width: '100%', padding: '8px' }}
                    />
                  </div>
                )}
              </div>

              <div className="flex gap-md" style={{ marginTop: 'var(--space-md)' }}>
                <button type="button" className="btn btn-secondary" style={{ flex: 1 }} onClick={() => setIsModalOpen(false)}>
                  Fechar
                </button>
                <button type="submit" className="btn btn-primary" style={{ flex: 1 }}>
                  Adicionar Item
                </button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* MODAL: IMPORTAR DA SEMANA */}
      {isImportModalOpen && (
        <div className="modal-overlay" onClick={() => setIsImportModalOpen(false)}>
          <div className="modal-content" onClick={(e) => e.stopPropagation()} style={{ maxWidth: 450 }}>
            <div className="modal-handle" />
            <h3 style={{ marginBottom: 'var(--space-md)' }}>📅 Importar Lista da Semana</h3>
            <p style={{ fontSize: '0.85rem', color: 'var(--text-secondary)', marginBottom: 'var(--space-md)' }}>
              Seleciona o início da semana que possui planejamento para importar os ingredientes necessários.
            </p>

            <div className="flex flex-col gap-md">
              <div>
                <label className="form-label">Data de Início da Semana</label>
                <input
                  type="date"
                  value={importDate}
                  onChange={(e) => setImportDate(e.target.value)}
                />
              </div>

              <div className="flex gap-md">
                <button type="button" className="btn btn-secondary" style={{ flex: 1 }} onClick={() => setIsImportModalOpen(false)}>
                  Cancelar
                </button>
                <button
                  type="button"
                  className="btn btn-primary"
                  style={{ flex: 1 }}
                  onClick={handleImportFromMealPlan}
                  disabled={importing}
                >
                  {importing ? 'Importando...' : 'Importar Lista'}
                </button>
              </div>
            </div>
          </div>
        </div>
      )}

      {/* MODAL: ESCANEAR NOTA FISCAL (OCR + GEMINI) */}
      {isNfceModalOpen && (
        <div className="modal-overlay" onClick={closeNfceModal}>
          <div className="modal-content" onClick={(e) => e.stopPropagation()} style={{ maxWidth: 450, width: '95%' }}>
            <div className="modal-handle" />
            <h3 style={{ marginBottom: 'var(--space-md)' }}>📸 Registrar Compra por Foto/Nota</h3>
            
            {ocrLoading ? (
              <div style={{ display: 'flex', flexDirection: 'column', alignItems: 'center', gap: 'var(--space-md)', padding: 'var(--space-lg) 0' }}>
                <div className="skeleton" style={{ width: 80, height: 80, borderRadius: '50%' }} />
                <span style={{ fontWeight: '600', color: 'var(--accent-primary)' }}>Processando cupom com Gemini...</span>
                <span style={{ fontSize: '0.85rem', color: 'var(--text-secondary)', textAlign: 'center' }}>
                  Aguarde enquanto o Gemini 3.5 Flash lê e categoriza os itens.
                </span>
              </div>
            ) : nfceItems.length > 0 ? (
              <div className="flex flex-col gap-md" style={{ maxHeight: '75vh', overflowY: 'auto', paddingRight: '4px' }}>
                <h4 style={{ margin: 0 }}>📋 Confirmar e Editar Itens</h4>
                
                <div>
                  <label className="form-label" style={{ fontSize: '0.85rem' }}>Data da Compra</label>
                  <input
                    type="date"
                    value={purchaseDate}
                    onChange={(e) => setPurchaseDate(e.target.value)}
                    style={{ padding: '8px', width: '100%', fontSize: '0.9rem' }}
                  />
                </div>

                <div className="flex flex-col gap-sm" style={{ maxHeight: '35vh', overflowY: 'auto', border: '1px solid rgba(255,255,255,0.08)', borderRadius: 'var(--border-radius-md)', padding: '8px' }}>
                  {nfceItems.map((item, idx) => (
                    <div
                      key={idx}
                      className="flex flex-col gap-xs"
                      style={{
                        borderBottom: '1px solid rgba(255,255,255,0.05)',
                        paddingBottom: '8px',
                        marginBottom: '8px',
                        border: item.requiresManualReview ? '1px solid var(--accent-danger)' : 'none',
                        padding: item.requiresManualReview ? '8px' : '0',
                        borderRadius: item.requiresManualReview ? 'var(--border-radius-sm)' : '0',
                        background: item.requiresManualReview ? 'rgba(239, 68, 68, 0.05)' : 'transparent'
                      }}
                    >
                      {item.requiresManualReview && (
                        <div style={{ fontSize: '0.75rem', color: 'var(--accent-danger)', fontWeight: 'bold', marginBottom: '4px' }}>
                          ⚠️ Revisão manual obrigatória: quantidade ou unidade inválida
                        </div>
                      )}
                      <div className="flex items-center gap-sm">
                        <input
                          type="checkbox"
                          checked={!!selectedNfceItems[idx]}
                          onChange={() => {
                            const nextChecks = { ...selectedNfceItems, [idx]: !selectedNfceItems[idx] };
                            setSelectedNfceItems(nextChecks);
                            const newTotal = nfceItems.reduce((sum, it, i) => {
                              if (!nextChecks[i]) return sum;
                              const qtyVal = parseFloat(String(it.quantity).replace(',', '.')) || 0;
                              const prcVal = parseFloat(String(it.price).replace(',', '.')) || 0;
                              return sum + (prcVal * qtyVal);
                            }, 0);
                            setNfceTotal(newTotal);
                          }}
                          style={{ transform: 'scale(1.1)' }}
                        />
                        <input
                          type="text"
                          value={item.name}
                          onChange={(e) => {
                            const updated = [...nfceItems];
                            updated[idx].name = e.target.value;
                            setNfceItems(updated);
                          }}
                          placeholder="Nome do produto"
                          style={{ flex: 1, padding: '4px 8px', fontSize: '0.85rem' }}
                        />
                      </div>
                      {item.mappedFrom && (
                        <div style={{ fontSize: '0.75rem', color: 'var(--accent-success)', paddingLeft: '24px', fontWeight: '600', marginTop: '-2px', marginBottom: '4px' }}>
                          ✨ Mapeado de: {item.mappedFrom}
                        </div>
                      )}
                      
                      <div className="grid grid-3" style={{ gap: '6px', paddingLeft: '24px' }}>
                        <div>
                          <label style={{ fontSize: '0.7rem', color: 'var(--text-secondary)' }}>Qtd</label>
                          <input
                            type="text"
                            inputMode="decimal"
                            value={item.quantity}
                            onChange={(e) => {
                              const updated = [...nfceItems];
                              updated[idx].quantity = e.target.value;
                              setNfceItems(updated);
                              const newTotal = updated.reduce((sum, it, i) => {
                                if (!selectedNfceItems[i]) return sum;
                                const qtyVal = parseFloat(String(it.quantity).replace(',', '.')) || 0;
                                const prcVal = parseFloat(String(it.price).replace(',', '.')) || 0;
                                return sum + (prcVal * qtyVal);
                              }, 0);
                              setNfceTotal(newTotal);
                            }}
                            style={{ padding: '4px 6px', fontSize: '0.8rem' }}
                          />
                        </div>
                        <div>
                          <label style={{ fontSize: '0.7rem', color: 'var(--text-secondary)' }}>Unidade</label>
                          <input
                            type="text"
                            value={item.unit}
                            onChange={(e) => {
                              const updated = [...nfceItems];
                              updated[idx].unit = e.target.value;
                              setNfceItems(updated);
                            }}
                            style={{ padding: '4px 6px', fontSize: '0.8rem' }}
                          />
                        </div>
                        <div>
                          <label style={{ fontSize: '0.7rem', color: 'var(--text-secondary)' }}>Preço Un.</label>
                          <input
                            type="text"
                            inputMode="decimal"
                            value={item.price}
                            onChange={(e) => {
                              const updated = [...nfceItems];
                              updated[idx].price = e.target.value;
                              setNfceItems(updated);
                              const newTotal = updated.reduce((sum, it, i) => {
                                if (!selectedNfceItems[i]) return sum;
                                const qtyVal = parseFloat(String(it.quantity).replace(',', '.')) || 0;
                                const prcVal = parseFloat(String(it.price).replace(',', '.')) || 0;
                                return sum + (prcVal * qtyVal);
                              }, 0);
                              setNfceTotal(newTotal);
                            }}
                            style={{ padding: '4px 6px', fontSize: '0.8rem' }}
                          />
                        </div>
                      </div>
                    </div>
                  ))}
                </div>

                <div className="flex justify-between items-center" style={{ padding: '8px 0', borderTop: '1px solid rgba(255,255,255,0.1)' }}>
                  <strong style={{ fontSize: '1rem' }}>Total Selecionado:</strong>
                  <strong style={{ color: 'var(--accent-success)', fontSize: '1.2rem' }}>R$ {nfceTotal.toFixed(2).replace('.', ',')}</strong>
                </div>

                <div className="flex gap-md" style={{ marginTop: 'var(--space-sm)' }}>
                  <button type="button" className="btn btn-secondary" style={{ flex: 1 }} onClick={closeNfceModal}>
                    Cancelar
                  </button>
                  <button type="button" className="btn btn-primary" style={{ flex: 1 }} onClick={handleConfirmNfceImport} disabled={isNfceLoading}>
                    {isNfceLoading ? 'Importando...' : 'Confirmar Importação'}
                  </button>
                </div>
              </div>
            ) : (
              <div className="flex flex-col gap-md">
                <p style={{ fontSize: '0.85rem', color: 'var(--text-secondary)' }}>
                  Tire uma foto do cupom de compras ou selecione um arquivo de imagem para extrair os itens e preços de forma 100% automatizada com Gemini.
                </p>

                <label className="btn btn-primary" style={{ display: 'flex', width: '100%', padding: 'var(--space-md)', justifyContent: 'center', cursor: 'pointer', gap: 'var(--space-sm)', fontSize: '0.95rem', alignItems: 'center' }}>
                  📷 Tirar Foto / Selecionar Imagem
                  <input
                    type="file"
                    accept="image/*"
                    capture="environment"
                    onChange={async (e) => {
                      await handleOcrUpload(e);
                    }}
                    style={{ display: 'none' }}
                  />
                </label>

                <div className="flex gap-md" style={{ marginTop: 'var(--space-sm)' }}>
                  <button type="button" className="btn btn-secondary" style={{ flex: 1 }} onClick={closeNfceModal}>
                    Cancelar
                  </button>
                </div>
              </div>
            )}
          </div>
        </div>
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
                <button className="btn btn-secondary" style={{ flex: 1 }} onClick={() => setIsNewListModalOpen(false)}>
                  Cancelar
                </button>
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
