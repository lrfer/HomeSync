import { useState } from 'react';
import { shoppingApi, mealPlanApi } from '../../services/api';
import { ShoppingItem } from '../../types';
import { useSnackbar } from '../../context/SnackbarContext';
import { showMessage } from '../../utils/showMessage';
import { AutocompleteInput } from '../AutocompleteInput';
import { Modal } from '../Modal';
import { Button, Chip } from '../ui';
import { useTranslation } from 'react-i18next';
import { formatCurrency } from '../../i18n/format';
import { ShoppingModeOverlay } from './ShoppingModeOverlay';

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
  const [isSubmitting, setIsSubmitting] = useState(false);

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
    if (!name.trim() || isSubmitting) return;
    setIsSubmitting(true);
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
    } finally {
      setIsSubmitting(false);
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

  // ── SHOPPING MODE ─────────────────────────────────────────────────────────
  if (isShoppingMode) {
    return (
      <ShoppingModeOverlay
        filteredItems={filteredItems}
        selectedListName={selectedListName}
        onReload={onReload}
        onToggleCheck={async (item) => onToggleCheck(item)}
        onFinishShoppingFromMode={(checkedIds, onSuccess) => onFinishShoppingFromMode(checkedIds, () => {
          onSuccess();
          setIsShoppingMode(false);
        })}
        onExitMode={() => setIsShoppingMode(false)}
      />
    );
  }

  // ── NORMAL MODE ───────────────────────────────────────────────────────────
  return (
    <div>
      {/* Tag filter + action buttons */}
      <div className="flex justify-between items-center u-mb-md u-flex-wrap u-gap-sm">
        <div className="flex gap-xs u-overflow-x-auto u-padding-bottom-4 u-max-width-100 u-scrollbar-width-none">
          <Chip variant="filter" selected={!selectedTag} onClick={() => onTagChange('')}>
            {t('checklist.filterAll')}
          </Chip>
          {allTags.map(tag => (
            <Chip key={tag} variant="filter" selected={selectedTag === tag} onClick={() => onTagChange(tag)}>
              {tag}
            </Chip>
          ))}
        </div>

        <div className="flex gap-xs u-w-full u-flex u-flex-wrap u-gap-8px">
          <Button variant="secondary" className="u-flex-1 u-white-space-nowrap" onClick={() => setIsImportModalOpen(true)}>
            {t('checklist.importWeek')}
          </Button>
          <Button variant="primary" className="u-flex-1 u-white-space-nowrap" onClick={() => setIsModalOpen(true)}>
            {t('checklist.newItem')}
          </Button>
          <Button variant="success" className="u-flex-1 u-white-space-nowrap" onClick={() => setIsShoppingMode(true)}>
            🛒 {t('checklist.startShopping')}
          </Button>
        </div>
      </div>

      {loading ? (
        <div className="skeleton u-w-full u-height-300" />
      ) : filteredItems.length > 0 ? (
        <div className="flex flex-col gap-sm">
          {filteredItems.map(item => (
            <div key={item.id} className="glass-card flex justify-between items-center u-padding-space-sm-space-md u-border-left-4px-solid-accent-primary u-transition-all-0-2s-ease">
              <div className="flex items-center gap-md u-flex-1">
                <input type="checkbox" checked={item.isChecked} onChange={() => onToggleCheck(item)} className="u-transform-scale-1-2 u-cursor-pointer" />
                <div>
                  <span className="u-font-semibold u-text-transform-capitalize">{item.name}</span>
                  <span className="u-text-secondary u-text-base u-margin-left-8">({item.quantity} {item.unit})</span>
                  {item.tags?.length > 0 && (
                    <div className="u-flex u-mt-1 u-gap-4">
                      {item.tags.map(t => (
                        <span key={t} className="tag"># {t}</span>
                      ))}
                    </div>
                  )}
                </div>
              </div>
              <div className="flex items-center gap-md">
                {item.price != null ? (
                  <span className="u-font-bold u-color-success">{formatCurrency(item.price)}</span>
                ) : (
                  <span className="u-text-sm u-text-secondary u-font-style-italic">{t('checklist.payLater')}</span>
                )}
                <Button variant="danger" size="sm" className="u-min-width-0" onClick={() => onDeleteItem(item.id!)}>✕</Button>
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
            <span className="u-text-xs u-color-success u-margin-top--4 u-display-block">
              {t('newItemModal.lastPrice', { price: lastPriceHint.toFixed(2).replace('.', ',') })}
            </span>
          )}
          <div className="u-flex u-gap-2 u-items-center">
            <input type="text" inputMode="decimal" placeholder={t('newItemModal.quantity', 'Qtd')} value={quantity} onChange={e => setQuantity(e.target.value)} required className="u-width-64" />
            <select value={unit} onChange={e => setUnit(e.target.value)} className="u-flex-1">
              <option value="un">un</option>
              <option value="g">g</option>
              <option value="ml">ml</option>
              <option value="kg">kg</option>
              <option value="L">L</option>
              <option value="colher de sopa">{t('units.spoon')}</option>
              <option value="xícara">{t('units.cup')}</option>
            </select>
          </div>
          <div className="u-flex u-gap-1 u-flex-wrap">
            {['un', 'g', 'ml', 'kg', 'L'].map(u => (
              <Chip key={u} variant="option" selected={unit === u} type="button" onClick={() => setUnit(u)}>
                {u}
              </Chip>
            ))}
          </div>
          <button
            type="button"
            onClick={() => setShowCategory(v => !v)}
            className="btn btn-secondary u-flex u-justify-between u-items-center"
          >
            <span>{t('newItemModal.tags')}<strong className="u-text-transform-capitalize">{tagsInput}</strong></span>
            <span className="u-text-secondary u-font-size-0-7rem">{showCategory ? '▲' : '▼'}</span>
          </button>
          {showCategory && (
            <div className="u-flex u-flex-wrap u-gap-1 u-padding-4px-0">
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
            className="u-font-semibold u-padding-2px-0 u-text-align-left u-justify-content-flex-start"
          >
            {showFinancialDetails ? t('newItemModal.hidePrice') : t('newItemModal.showPrice')}
          </Button>
          {showFinancialDetails && (
            <input type="text" inputMode="decimal" placeholder={t('newItemModal.pricePlaceholder')} value={price} onChange={e => setPrice(e.target.value)} />
          )}
          <div className="flex gap-md u-mt-1">
            <Button type="button" variant="secondary" className="u-flex-1" onClick={() => setIsModalOpen(false)} disabled={isSubmitting}>{t('common:action.close')}</Button>
            <Button type="submit" variant="primary" className="u-flex-1" disabled={isSubmitting}>
              {isSubmitting ? 'Salvando...' : t('common:action.add')}
            </Button>
          </div>
        </form>
      </Modal>

      {/* MODAL: IMPORTAR DA SEMANA */}
      <Modal isOpen={isImportModalOpen} onClose={() => setIsImportModalOpen(false)} title={t('importModal.title')} center>
        <p className="u-text-sm u-text-secondary u-mb-md">
          {t('importModal.description')}
        </p>
        <div className="flex flex-col gap-md">
          <div>
            <label className="form-label">{t('importModal.dateLabel')}</label>
            <input type="date" value={importDate} onChange={e => setImportDate(e.target.value)} />
          </div>
          <div className="flex gap-md">
            <Button type="button" variant="secondary" className="u-flex-1" onClick={() => setIsImportModalOpen(false)}>{t('common:action.cancel')}</Button>
            <Button type="button" variant="primary" className="u-flex-1" onClick={handleImportFromMealPlan} disabled={importing}>
              {importing ? t('importModal.importing') : t('importModal.importBtn')}
            </Button>
          </div>
        </div>
      </Modal>
    </div>
  );
}
