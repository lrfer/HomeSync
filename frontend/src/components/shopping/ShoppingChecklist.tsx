import { useState, useRef, useEffect } from 'react';
import { shoppingApi, mealPlanApi } from '../../services/api';
import { ShoppingItem } from '../../types';
import { useSnackbar } from '../../context/SnackbarContext';
import { showMessage } from '../../utils/showMessage';
import { AutocompleteInput } from '../AutocompleteInput';
import { Modal } from '../Modal';
import { ConfirmDialog } from '../ConfirmDialog';

interface ShoppingChecklistProps {
  filteredItems: ShoppingItem[];
  loading: boolean;
  allTags: string[];
  selectedTag: string;
  onTagChange: (tag: string) => void;
  onToggleCheck: (item: ShoppingItem) => void;
  onDeleteItem: (id: string) => void;
  profileId: string | null;
  selectedListName: string;
  onReload: () => void;
  onFinishShoppingFromMode: (checkedIds: Set<string>, onSuccess: () => void) => void;
}

function getItemTags(item: ShoppingItem): string[] {
  return item.tags?.length ? item.tags : ['geral'];
}

function getUniqueTags(items: ShoppingItem[]): string[] {
  const set = new Set<string>();
  items.forEach(i => getItemTags(i).forEach(t => set.add(t)));
  return Array.from(set);
}

function getDrawerItems(
  items: ShoppingItem[],
  tag: string,
  checkedIds: Set<string>,
): { item: ShoppingItem; isPrimary: boolean; isLocallyChecked: boolean }[] {
  const forTag = items.filter(i => getItemTags(i).includes(tag));
  const uncheckedPrimary = forTag
    .filter(i => !checkedIds.has(i.id ?? '') && getItemTags(i)[0] === tag)
    .map(i => ({ item: i, isPrimary: true, isLocallyChecked: false }));
  const uncheckedSecondary = forTag
    .filter(i => !checkedIds.has(i.id ?? '') && getItemTags(i)[0] !== tag)
    .map(i => ({ item: i, isPrimary: false, isLocallyChecked: false }));
  const checked = forTag
    .filter(i => checkedIds.has(i.id ?? ''))
    .map(i => ({ item: i, isPrimary: getItemTags(i)[0] === tag, isLocallyChecked: true }));
  return [...uncheckedPrimary, ...uncheckedSecondary, ...checked];
}

export function ShoppingChecklist({
  filteredItems,
  loading,
  allTags,
  selectedTag,
  onTagChange,
  onToggleCheck,
  onDeleteItem,
  profileId,
  selectedListName,
  onReload,
  onFinishShoppingFromMode,
}: ShoppingChecklistProps) {
  const { showSnackbar } = useSnackbar();
  const alert = (msg: string) => showMessage(showSnackbar, msg);

  const [isShoppingMode, setIsShoppingMode] = useState(false);
  const [openDrawers, setOpenDrawers] = useState<Record<string, boolean>>({});
  const isDrawerOpen = (tag: string) => openDrawers[tag] !== false;
  const toggleDrawer = (tag: string) =>
    setOpenDrawers(prev => ({ ...prev, [tag]: !isDrawerOpen(tag) }));

  // --- Shopping mode local state (no API calls until exit) ---
  const [checkedIds, setCheckedIds] = useState<Set<string>>(new Set());
  const [showExitModal, setShowExitModal] = useState(false);
  const [markingBought, setMarkingBought] = useState(false);
  const lastTapRef = useRef<{ id: string; time: number } | null>(null);
  
  const [confirmState, setConfirmState] = useState<{ title: string; message: string; onConfirm: () => void } | null>(null);

  function handleFinishShoppingFromMode() {
    onFinishShoppingFromMode(checkedIds, () => {
      setCheckedIds(new Set());
      setIsShoppingMode(false);
    });
  }

  // Trava o scroll do body no Android WebView enquanto o modo compra está ativo,
  // evitando que o overlay fixo seja "rolado" pelo scroll da página por baixo.
  useEffect(() => {
    if (!isShoppingMode) return;
    const scrollY = window.scrollY;
    const body = document.body;
    body.style.overflow = 'hidden';
    body.style.position = 'fixed';
    body.style.top = `-${scrollY}px`;
    body.style.width = '100%';
    return () => {
      body.style.overflow = '';
      body.style.position = '';
      body.style.top = '';
      body.style.width = '';
      window.scrollTo(0, scrollY);
    };
  }, [isShoppingMode]);

  function enterShoppingMode() {
    setCheckedIds(new Set());
    lastTapRef.current = null;
    setOpenDrawers({});
    setIsShoppingMode(true);
  }

  function handleShoppingTap(itemId: string) {
    const isChecked = checkedIds.has(itemId);
    const now = Date.now();

    if (!isChecked) {
      // Single tap on unchecked → mark as bought
      setCheckedIds(prev => new Set([...prev, itemId]));
      lastTapRef.current = { id: itemId, time: now };
      if ('vibrate' in navigator) navigator.vibrate(30);
    } else {
      // Tap on already-checked → double-tap within 400ms unmarks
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
    if (checkedIds.size === 0) {
      setIsShoppingMode(false);
      return;
    }
    setShowExitModal(true);
  }

  async function handleConfirmExit(markAsBought: boolean) {
    setShowExitModal(false);
    if (markAsBought && checkedIds.size > 0) {
      setMarkingBought(true);
      // Snapshot the items to mark before the loop modifies filteredItems
      const itemsToMark = filteredItems.filter(i => i.id && checkedIds.has(i.id));
      for (const item of itemsToMark) {
        try {
          await onToggleCheck(item);
        } catch (e) {
          console.error('Erro ao marcar item como comprado:', item.name, e);
        }
      }
      setMarkingBought(false);
      onReload();
    }
    setCheckedIds(new Set());
    lastTapRef.current = null;
    setIsShoppingMode(false);
  }

  // Add item form state
  const [isModalOpen, setIsModalOpen] = useState(false);
  const [name, setName] = useState('');
  const [quantity, setQuantity] = useState('1');
  const [unit, setUnit] = useState('un');
  const [price, setPrice] = useState('');
  const [tagsInput, setTagsInput] = useState('geral');
  const [lastPriceHint, setLastPriceHint] = useState<number | null>(null);
  const [showFinancialDetails, setShowFinancialDetails] = useState(false);
  const [showCategory, setShowCategory] = useState(false);

  // Import from meal plan state
  const [isImportModalOpen, setIsImportModalOpen] = useState(false);
  const [importDate, setImportDate] = useState(() => {
    const today = new Date();
    const diff = today.getDate() - today.getDay();
    const start = new Date(today.setDate(diff));
    return start.toISOString().split('T')[0];
  });
  const [importing, setImporting] = useState(false);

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
      listName: selectedListName,
    };
    try {
      await shoppingApi.create(payload);
      alert('Item adicionado!');
      setName(''); setQuantity('1'); setUnit('un'); setPrice('');
      setLastPriceHint(null); setShowFinancialDetails(false); setShowCategory(false);
      onReload();
    } catch (err: any) {
      alert('Erro ao salvar item: ' + err.message);
    }
  }

  async function handleImportFromMealPlan() {
    setImporting(true);
    try {
      const raw = await mealPlanApi.getShoppingList(importDate);
      if (!raw?.length) {
        alert('Nenhum ingrediente em falta no planejamento desta semana!');
        setImporting(false); setIsImportModalOpen(false); return;
      }
      await shoppingApi.createBatch(raw.map(x => ({
        name: x.name, quantity: x.needed, unit: x.unit,
        price: x.estimatedCost > 0 ? x.estimatedCost / x.needed : null,
        isChecked: false, tags: ['alimentação', 'planejado'],
        profileId: profileId || undefined, listName: selectedListName,
      })));
      setIsImportModalOpen(false); onReload();
      alert('Lista semanal importada!');
    } catch (err: any) {
      alert('Erro ao importar: ' + err.message);
    }
    setImporting(false);
  }

  const checkedCount = checkedIds.size;
  const tags = getUniqueTags(filteredItems);

  // ── SHOPPING MODE ─────────────────────────────────────────────────────────
  if (isShoppingMode) {
    return (
      <div className="shopping-mode">
        {confirmState && (
          <ConfirmDialog
            title={confirmState.title}
            message={confirmState.message}
            danger
            onConfirm={confirmState.onConfirm}
            onCancel={() => setConfirmState(null)}
          />
        )}
        <div className="shopping-mode-header">
          <div style={{ minWidth: 0, flex: 1, paddingRight: '8px' }}>
            <div style={{ fontWeight: '700', fontSize: '1.05rem', overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }}>
              🛒 {selectedListName}
            </div>
            <div style={{ fontSize: '0.72rem', color: 'var(--text-secondary)', marginTop: 1, display: 'flex', flexDirection: 'column', gap: '2px' }}>
              <span>{checkedCount} de {filteredItems.length} comprados</span>
              {checkedCount > 0 && (
                <span style={{ color: 'var(--text-secondary)', fontStyle: 'italic', fontSize: '0.65rem' }}>
                  (toque duplo rápido para desriscar)
                </span>
              )}
            </div>
          </div>
          <button
            className="btn btn-secondary"
            style={{ padding: '4px 8px', fontSize: '0.7rem', whiteSpace: 'nowrap', flexShrink: 0, height: '28px' }}
            onClick={handleExitPress}
            disabled={markingBought}
          >
            {markingBought ? '...' : '✕ Sair'}
          </button>
        </div>

        {/* Progress bar */}
        <div style={{ height: 3, background: 'var(--bg-secondary)', flexShrink: 0 }}>
          <div style={{
            height: '100%',
            width: `${filteredItems.length > 0 ? (checkedCount / filteredItems.length) * 100 : 0}%`,
            background: 'var(--gradient-accent)',
            transition: 'width 0.3s ease',
          }} />
        </div>

        {/* Drawers (sticky headers resolve scroll issue) */}
        <div className="shopping-mode-body">
          {filteredItems.length === 0 ? (
            <div className="empty-state"><div className="empty-state-icon">🛒</div><p>Lista vazia!</p></div>
          ) : (
            tags.map(tag => {
              const rows = getDrawerItems(filteredItems, tag, checkedIds);
              if (rows.length === 0) return null;
              const open = isDrawerOpen(tag);
              const doneInGroup = rows.filter(r => r.isLocallyChecked).length;

              return (
                <div key={tag} className="shopping-drawer">
                  {/* Sticky header */}
                  <div className="shopping-drawer-header" onClick={() => toggleDrawer(tag)}>
                    <span>{tag}</span>
                    <div style={{ display: 'flex', alignItems: 'center', gap: 8 }}>
                      {doneInGroup > 0 && (
                        <span style={{ fontSize: '0.72rem', color: 'var(--success)', fontWeight: '600' }}>
                          {doneInGroup}/{rows.length} ✓
                        </span>
                      )}
                      {doneInGroup === 0 && (
                        <span style={{ fontSize: '0.72rem', color: 'var(--text-secondary)' }}>
                          {rows.length}
                        </span>
                      )}
                      <span style={{
                        fontSize: '0.72rem', color: 'var(--text-secondary)',
                        display: 'inline-block', transition: 'transform 0.2s',
                        transform: open ? 'rotate(180deg)' : undefined,
                      }}>▼</span>
                    </div>
                  </div>

                  {open && (
                    <div className="shopping-drawer-body">
                      {rows.map(({ item, isPrimary, isLocallyChecked }) => (
                        <ShoppingModeItem
                          key={`${item.id}-${tag}`}
                          item={item}
                          isLocallyChecked={isLocallyChecked}
                          isPrimary={isPrimary}
                          onTap={() => handleShoppingTap(item.id!)}
                        />
                      ))}
                    </div>
                  )}
                </div>
              );
            })
          )}
        </div>

        {/* Exit confirm modal */}
        <Modal
          isOpen={showExitModal}
          onClose={() => setShowExitModal(false)}
          title="Sair do Modo Compra"
          vCenter
        >
          <p style={{ marginBottom: 'var(--space-sm)' }}>
            Você marcou <strong>{checkedIds.size}</strong> item{checkedIds.size !== 1 ? 'ns' : ''} como comprado{checkedIds.size !== 1 ? 's' : ''}.
          </p>
          <p style={{ fontSize: '0.85rem', color: 'var(--text-secondary)', marginBottom: 'var(--space-md)' }}>
            Deseja registrar as compras e abastecer a dispensa?
          </p>
          <div className="flex gap-md">
            <button className="btn btn-secondary" style={{ flex: 1 }} onClick={() => handleConfirmExit(false)}>
              Não registrar
            </button>
            <button className="btn btn-primary" style={{ flex: 1 }} onClick={() => handleConfirmExit(true)}>
              ✓ Registrar
            </button>
          </div>
        </Modal>

        <div style={{ padding: 'var(--space-md)', background: 'var(--bg-secondary)', borderTop: '1px solid var(--border-color)', display: 'flex', gap: '8px', flexShrink: 0 }}>
          <button
            className="btn btn-primary"
            onClick={handleFinishShoppingFromMode}
            disabled={markingBought}
            style={{
              flex: 1,
              padding: '12px',
              fontSize: '0.95rem',
              borderRadius: 'var(--border-radius-md)',
              boxShadow: 'var(--shadow-glow)',
            }}
          >
            🏁 Finalizar Compras da Lista
          </button>
        </div>
      </div>
    );
  }

  // ── NORMAL MODE ───────────────────────────────────────────────────────────
  return (
    <div>
      {/* Tag filter + action buttons */}
      <div className="flex justify-between items-center" style={{ marginBottom: 'var(--space-md)', flexWrap: 'wrap', gap: 'var(--space-sm)' }}>
        <div className="flex gap-xs" style={{ overflowX: 'auto', paddingBottom: 4, maxWidth: '100%', scrollbarWidth: 'none' }}>
          <button className={`tag ${!selectedTag ? 'tag-category' : ''}`} style={{ padding: '4px 10px', fontSize: '0.75rem', cursor: 'pointer' }} onClick={() => onTagChange('')}>
            Todas
          </button>
          {allTags.map(tag => (
            <button key={tag} className={`tag ${selectedTag === tag ? 'tag-category' : ''}`} style={{ padding: '4px 10px', fontSize: '0.75rem', cursor: 'pointer' }} onClick={() => onTagChange(tag)}>
              {tag}
            </button>
          ))}
        </div>

        <div className="flex gap-xs" style={{ width: '100%', display: 'flex', gap: '8px', flexWrap: 'wrap' }}>
          <button className="btn btn-secondary" style={{ flex: 1, padding: '10px 12px', fontSize: '0.85rem', whiteSpace: 'nowrap' }} onClick={() => setIsImportModalOpen(true)}>
            📅 Importar da Semana
          </button>
          <button className="btn btn-primary" style={{ flex: 1, padding: '10px 12px', fontSize: '0.85rem', whiteSpace: 'nowrap' }} onClick={() => setIsModalOpen(true)}>
            ＋ Novo Item
          </button>
          <button className="btn btn-secondary" style={{ flex: 1, padding: '10px 12px', fontSize: '0.85rem', whiteSpace: 'nowrap' }} onClick={enterShoppingMode}>
            🛒 Modo Compra
          </button>
        </div>
      </div>

      {loading ? (
        <div className="skeleton" style={{ height: 300, width: '100%' }} />
      ) : filteredItems.length > 0 ? (
        <div className="flex flex-col gap-sm">
          {filteredItems.map(item => (
            <div key={item.id} className="glass-card flex justify-between items-center" style={{ padding: 'var(--space-sm) var(--space-md)', borderLeft: '4px solid var(--accent-primary)', transition: 'all 0.2s ease' }}>
              <div className="flex items-center gap-md" style={{ flex: 1 }}>
                <input type="checkbox" checked={item.isChecked} onChange={() => onToggleCheck(item)} style={{ transform: 'scale(1.2)', cursor: 'pointer' }} />
                <div>
                  <span style={{ fontWeight: '600', textTransform: 'capitalize' }}>{item.name}</span>
                  <span style={{ marginLeft: 8, color: 'var(--text-secondary)', fontSize: '0.9rem' }}>({item.quantity} {item.unit})</span>
                  {item.tags?.length > 0 && (
                    <div style={{ display: 'flex', gap: 4, marginTop: 4 }}>
                      {item.tags.map(t => (
                        <span key={t} style={{ fontSize: '0.7rem', background: 'var(--bg-secondary)', padding: '2px 6px', borderRadius: 4, color: 'var(--text-secondary)' }}>#{t}</span>
                      ))}
                    </div>
                  )}
                </div>
              </div>
              <div className="flex items-center gap-md">
                {item.price != null ? (
                  <span style={{ fontWeight: 'bold', color: 'var(--accent-success)' }}>R$ {item.price.toFixed(2).replace('.', ',')}</span>
                ) : (
                  <span style={{ fontStyle: 'italic', fontSize: '0.8rem', color: 'var(--text-secondary)' }}>Pagar depois</span>
                )}
                <button className="btn btn-danger" style={{ padding: '6px 10px', minWidth: 0 }} onClick={() => onDeleteItem(item.id!)}>✕</button>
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

      {/* MODAL: NOVO ITEM */}
      <Modal isOpen={isModalOpen} onClose={() => setIsModalOpen(false)} title="Novo Item" vCenter>
        <form onSubmit={handleAddItem} className="flex flex-col gap-sm">
          <AutocompleteInput
            value={name} onChange={setName}
            onSelectSuggestion={(n, u) => { setName(n); if (u) setUnit(u); }}
            placeholder="Ex: banana" context="shopping" required
          />
          {lastPriceHint !== null && (
            <span style={{ fontSize: '0.75rem', color: 'var(--accent-success)', marginTop: -4, display: 'block' }}>
              💡 Último preço: R$ {lastPriceHint.toFixed(2).replace('.', ',')}
            </span>
          )}
          <div style={{ display: 'flex', gap: 8, alignItems: 'center' }}>
            <input type="text" inputMode="decimal" value={quantity} onChange={e => setQuantity(e.target.value)} required style={{ width: 64 }} />
            <select value={unit} onChange={e => setUnit(e.target.value)} style={{ flex: 1 }}>
              <option value="un">un</option>
              <option value="g">g</option>
              <option value="ml">ml</option>
              <option value="kg">kg</option>
              <option value="L">L</option>
              <option value="colher de sopa">col. sopa</option>
              <option value="xícara">xícara</option>
            </select>
            {['un', 'g', 'ml'].map(u => (
              <button key={u} type="button" onClick={() => setUnit(u)} style={{ padding: '6px 10px', fontSize: '0.75rem', borderRadius: 12, background: unit === u ? 'var(--accent-primary)' : 'var(--bg-secondary)', color: unit === u ? '#fff' : 'var(--text-secondary)', border: '1px solid var(--border-color)', cursor: 'pointer', whiteSpace: 'nowrap' }}>{u}</button>
            ))}
          </div>
          <button type="button" onClick={() => setShowCategory(v => !v)} style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', background: 'var(--bg-secondary)', border: '1px solid var(--border-color)', borderRadius: 8, padding: '8px 12px', cursor: 'pointer', color: 'var(--text-primary)', fontSize: '0.85rem' }}>
            <span>Tags: <strong style={{ textTransform: 'capitalize' }}>{tagsInput}</strong></span>
            <span style={{ fontSize: '0.7rem', color: 'var(--text-secondary)' }}>{showCategory ? '▲' : '▼'}</span>
          </button>
          {showCategory && (
            <div style={{ display: 'flex', flexWrap: 'wrap', gap: 6, padding: '4px 0' }}>
              {['Hortifruti', 'Açougue', 'Laticínios', 'Limpeza', 'Mercearia', 'Padaria', 'Outros'].map(c => {
                const sel = tagsInput.toLowerCase() === c.toLowerCase();
                return (
                  <span key={c} onClick={() => { setTagsInput(c.toLowerCase()); setShowCategory(false); }} style={{ fontSize: '0.8rem', padding: '5px 12px', borderRadius: 12, background: sel ? 'var(--accent-primary)' : 'var(--bg-secondary)', color: sel ? '#fff' : 'var(--text-secondary)', cursor: 'pointer', border: sel ? '1px solid var(--accent-primary)' : '1px solid var(--border-color)' }}>{c}</span>
                );
              })}
            </div>
          )}
          <button type="button" onClick={() => setShowFinancialDetails(v => !v)} style={{ background: 'none', border: 'none', color: 'var(--accent-primary)', fontSize: '0.82rem', cursor: 'pointer', padding: '2px 0', fontWeight: '600', textAlign: 'left' }}>
            {showFinancialDetails ? '− Ocultar preço' : '＋ Informar preço (opcional)'}
          </button>
          {showFinancialDetails && (
            <input type="text" inputMode="decimal" placeholder="Ex: 5,50" value={price} onChange={e => setPrice(e.target.value)} />
          )}
          <div className="flex gap-md" style={{ marginTop: 4 }}>
            <button type="button" className="btn btn-secondary" style={{ flex: 1 }} onClick={() => setIsModalOpen(false)}>Fechar</button>
            <button type="submit" className="btn btn-primary" style={{ flex: 1 }}>Adicionar</button>
          </div>
        </form>
      </Modal>

      {/* MODAL: IMPORTAR DA SEMANA */}
      <Modal isOpen={isImportModalOpen} onClose={() => setIsImportModalOpen(false)} title="📅 Importar Lista da Semana" vCenter>
        <p style={{ fontSize: '0.85rem', color: 'var(--text-secondary)', marginBottom: 'var(--space-md)' }}>
          Seleciona o início da semana para importar os ingredientes necessários.
        </p>
        <div className="flex flex-col gap-md">
          <div>
            <label className="form-label">Data de Início da Semana</label>
            <input type="date" value={importDate} onChange={e => setImportDate(e.target.value)} />
          </div>
          <div className="flex gap-md">
            <button type="button" className="btn btn-secondary" style={{ flex: 1 }} onClick={() => setIsImportModalOpen(false)}>Cancelar</button>
            <button type="button" className="btn btn-primary" style={{ flex: 1 }} onClick={handleImportFromMealPlan} disabled={importing}>
              {importing ? 'Importando...' : 'Importar Lista'}
            </button>
          </div>
        </div>
      </Modal>
    </div>
  );
}

function ShoppingModeItem({
  item,
  isLocallyChecked,
  isPrimary,
  onTap,
}: {
  item: ShoppingItem;
  isLocallyChecked: boolean;
  isPrimary: boolean;
  onTap: () => void;
}) {
  return (
    <div
      className={`shopping-mode-item${isLocallyChecked ? ' checked' : ''}${!isPrimary ? ' secondary-tag' : ''}`}
      onClick={onTap}
    >
      <div className="shopping-mode-item-check">
        {isLocallyChecked && '✓'}
      </div>
      <span className="shopping-mode-item-name">{item.name}</span>
      <span className="shopping-mode-item-qty">{item.quantity} {item.unit}</span>
    </div>
  );
}
