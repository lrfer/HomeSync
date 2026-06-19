import { useState, useRef, useEffect } from 'react';
import { shoppingApi, mealPlanApi } from '../../services/api';
import { ShoppingItem } from '../../types';
import { useSnackbar } from '../../context/SnackbarContext';
import { showMessage } from '../../utils/showMessage';
import { AutocompleteInput } from '../AutocompleteInput';
import { Modal } from '../Modal';
import { ConfirmDialog } from '../ConfirmDialog';
import { Button, Chip } from '../ui';
import { useTranslation } from 'react-i18next';
import { formatCurrency } from '../../i18n/format';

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
  const { t } = useTranslation(['shopping', 'common']);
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
      alert(t('list.addItemSuccess'));
      setName(''); setQuantity('1'); setUnit('un'); setPrice('');
      setLastPriceHint(null); setShowFinancialDetails(false); setShowCategory(false);
      onReload();
    } catch (err: any) {
      alert(t('list.addItemError') + err.message);
    }
  }

  async function handleImportFromMealPlan() {
    setImporting(true);
    try {
      const raw = await mealPlanApi.getShoppingList(importDate);
      if (!raw?.length) {
        alert(t('importModal.emptyWarning'));
        setImporting(false); setIsImportModalOpen(false); return;
      }
      await shoppingApi.createBatch(raw.map(x => ({
        name: x.name, quantity: x.needed, unit: x.unit,
        price: x.estimatedCost > 0 ? x.estimatedCost / x.needed : null,
        isChecked: false, tags: ['alimentação', 'planejado'],
        profileId: profileId || undefined, listName: selectedListName,
      })));
      setIsImportModalOpen(false); onReload();
      alert(t('list.importSuccess'));
    } catch (err: any) {
      alert(t('list.importError') + err.message);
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
              <span>{t('mode.boughtCount', { checked: checkedCount, total: filteredItems.length })}</span>
              {checkedCount > 0 && (
                <span style={{ color: 'var(--text-secondary)', fontStyle: 'italic', fontSize: '0.65rem' }}>
                  {t('mode.doubleTapHint')}
                </span>
              )}
            </div>
          </div>
          <Button
            variant="secondary"
            size="sm"
            style={{ whiteSpace: 'nowrap', flexShrink: 0, height: '28px' }}
            onClick={handleExitPress}
            disabled={markingBought}
          >
            {markingBought ? '...' : t('mode.exit')}
          </Button>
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
            <div className="empty-state"><div className="empty-state-icon">🛒</div><p>{t('list.empty')}</p></div>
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
          title={t('mode.exitModalTitle')}
          center
        >
          <p style={{ marginBottom: 'var(--space-sm)' }} dangerouslySetInnerHTML={{ __html: t('mode.exitModalMarked', { count: checkedIds.size }) }} />
          <p style={{ fontSize: '0.85rem', color: 'var(--text-secondary)', marginBottom: 'var(--space-md)' }}>
            {t('mode.exitModalAsk')}
          </p>
          <div className="flex gap-md">
            <Button variant="secondary" style={{ flex: 1 }} onClick={() => handleConfirmExit(false)}>
              {t('mode.exitModalNo')}
            </Button>
            <Button variant="primary" style={{ flex: 1 }} onClick={() => handleConfirmExit(true)}>
              {t('mode.exitModalYes')}
            </Button>
          </div>
        </Modal>

        <div style={{ padding: 'var(--space-md)', background: 'var(--bg-secondary)', borderTop: '1px solid var(--border-color)', display: 'flex', gap: '8px', flexShrink: 0 }}>
          <Button
            variant="primary"
            size="lg"
            onClick={handleFinishShoppingFromMode}
            disabled={markingBought}
            style={{ flex: 1 }}
          >
            {t('list.finishList')}
          </Button>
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
          <Chip variant="filter" selected={!selectedTag} onClick={() => onTagChange('')}>
            {t('checklist.filterAll')}
          </Chip>
          {allTags.map(tag => (
            <Chip key={tag} variant="filter" selected={selectedTag === tag} onClick={() => onTagChange(tag)}>
              {tag}
            </Chip>
          ))}
        </div>

        <div className="flex gap-xs" style={{ width: '100%', display: 'flex', gap: '8px', flexWrap: 'wrap' }}>
          <Button variant="secondary" style={{ flex: 1, whiteSpace: 'nowrap' }} onClick={() => setIsImportModalOpen(true)}>
            {t('checklist.importWeek')}
          </Button>
          <Button variant="primary" style={{ flex: 1, whiteSpace: 'nowrap' }} onClick={() => setIsModalOpen(true)}>
            {t('checklist.newItem')}
          </Button>
          <Button variant="secondary" style={{ flex: 1, whiteSpace: 'nowrap' }} onClick={enterShoppingMode}>
            {t('checklist.shoppingMode')}
          </Button>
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
                        <span key={t} className="tag"># {t}</span>
                      ))}
                    </div>
                  )}
                </div>
              </div>
              <div className="flex items-center gap-md">
                {item.price != null ? (
                  <span style={{ fontWeight: 'bold', color: 'var(--success)' }}>{formatCurrency(item.price)}</span>
                ) : (
                  <span style={{ fontStyle: 'italic', fontSize: '0.8rem', color: 'var(--text-secondary)' }}>{t('checklist.payLater')}</span>
                )}
                <Button variant="danger" size="sm" style={{ minWidth: 0 }} onClick={() => onDeleteItem(item.id!)}>✕</Button>
              </div>
            </div>
          ))}
        </div>
      ) : (
        <div className="empty-state">
          <div className="empty-state-icon">🛒</div>
          <p>{t('list.emptyState')}</p>
        </div>
      )}

      {/* MODAL: NOVO ITEM */}
      <Modal isOpen={isModalOpen} onClose={() => setIsModalOpen(false)} title={t('newItemModal.title')} center>
        <form onSubmit={handleAddItem} className="flex flex-col gap-sm">
          <AutocompleteInput
            value={name} onChange={setName}
            onSelectSuggestion={(n, u) => { setName(n); if (u) setUnit(u); }}
            placeholder={t('newItemModal.placeholder')} context="shopping" required
          />
          {lastPriceHint !== null && (
            <span style={{ fontSize: '0.75rem', color: 'var(--success)', marginTop: -4, display: 'block' }}>
              {t('newItemModal.lastPrice', { price: lastPriceHint.toFixed(2).replace('.', ',') })}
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
              <Chip key={u} variant="option" selected={unit === u} type="button" onClick={() => setUnit(u)}>
                {u}
              </Chip>
            ))}
          </div>
          <button
            type="button"
            onClick={() => setShowCategory(v => !v)}
            className="btn btn-secondary"
            style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}
          >
            <span>{t('newItemModal.tags')}<strong style={{ textTransform: 'capitalize' }}>{tagsInput}</strong></span>
            <span style={{ fontSize: '0.7rem', color: 'var(--text-secondary)' }}>{showCategory ? '▲' : '▼'}</span>
          </button>
          {showCategory && (
            <div style={{ display: 'flex', flexWrap: 'wrap', gap: 6, padding: '4px 0' }}>
              {['Hortifruti', 'Açougue', 'Laticínios', 'Limpeza', 'Mercearia', 'Padaria', 'Outros'].map(c => (
                <Chip
                  key={c}
                  variant="option"
                  selected={tagsInput.toLowerCase() === c.toLowerCase()}
                  type="button"
                  onClick={() => { setTagsInput(c.toLowerCase()); setShowCategory(false); }}
                >
                  {c}
                </Chip>
              ))}
            </div>
          )}
          <Button
            type="button"
            variant="ghost"
            onClick={() => setShowFinancialDetails(v => !v)}
            style={{ padding: '2px 0', fontWeight: '600', textAlign: 'left', justifyContent: 'flex-start' }}
          >
            {showFinancialDetails ? t('newItemModal.hidePrice') : t('newItemModal.showPrice')}
          </Button>
          {showFinancialDetails && (
            <input type="text" inputMode="decimal" placeholder={t('newItemModal.pricePlaceholder')} value={price} onChange={e => setPrice(e.target.value)} />
          )}
          <div className="flex gap-md" style={{ marginTop: 4 }}>
            <Button type="button" variant="secondary" style={{ flex: 1 }} onClick={() => setIsModalOpen(false)}>{t('common:action.close')}</Button>
            <Button type="submit" variant="primary" style={{ flex: 1 }}>{t('common:action.add')}</Button>
          </div>
        </form>
      </Modal>

      {/* MODAL: IMPORTAR DA SEMANA */}
      <Modal isOpen={isImportModalOpen} onClose={() => setIsImportModalOpen(false)} title={t('importModal.title')} center>
        <p style={{ fontSize: '0.85rem', color: 'var(--text-secondary)', marginBottom: 'var(--space-md)' }}>
          {t('importModal.description')}
        </p>
        <div className="flex flex-col gap-md">
          <div>
            <label className="form-label">{t('importModal.dateLabel')}</label>
            <input type="date" value={importDate} onChange={e => setImportDate(e.target.value)} />
          </div>
          <div className="flex gap-md">
            <Button type="button" variant="secondary" style={{ flex: 1 }} onClick={() => setIsImportModalOpen(false)}>{t('common:action.cancel')}</Button>
            <Button type="button" variant="primary" style={{ flex: 1 }} onClick={handleImportFromMealPlan} disabled={importing}>
              {importing ? t('importModal.importing') : t('importModal.importBtn')}
            </Button>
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
