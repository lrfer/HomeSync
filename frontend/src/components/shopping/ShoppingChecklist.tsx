import { useState, memo } from 'react';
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
import { AddItemModal } from './AddItemModal';
import { ImportFromMealPlanModal } from './ImportFromMealPlanModal';

const ShoppingListItem = memo(({ 
  item, 
  onToggleCheck, 
  onDeleteItem
}: { 
  item: ShoppingItem, 
  onToggleCheck: (item: ShoppingItem) => void, 
  onDeleteItem: (id: string) => void
}) => {
  const { t } = useTranslation(['shopping', 'common']);
  return (
    <div className="glass-card flex justify-between items-center u-padding-space-sm-space-md u-border-left-4px-solid-accent-primary u-transition-all-0-2s-ease">
      <div className="flex items-center gap-md u-flex-1">
        <input type="checkbox" checked={item.isChecked} onChange={() => onToggleCheck(item)} className="u-transform-scale-1-2 u-cursor-pointer" />
        <div>
          <span className="u-font-semibold u-text-transform-capitalize">{item.name}</span>
          <span className="u-text-secondary u-text-base u-margin-left-8">({item.quantity} {item.unit})</span>
          {item.tags && item.tags.length > 0 && (
            <div className="u-flex u-mt-1 u-gap-4">
              {item.tags.map(tag => (
                <span key={tag} className="tag"># {tag}</span>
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
  );
});

interface ShoppingChecklistProps {
  /** Itens exibidos na LISTA — inclui os já marcados (marcar não some com o item). */
  filteredItems: ShoppingItem[];
  /** Itens do MODO COMPRAS (overlay) — só o que ainda falta comprar. */
  shoppingModeItems: ShoppingItem[];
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

export const ShoppingChecklist = memo(function ShoppingChecklist({
  filteredItems,
  shoppingModeItems,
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
  const [isModalOpen, setIsModalOpen] = useState(false);
  const [isImportModalOpen, setIsImportModalOpen] = useState(false);

  // ── SHOPPING MODE ─────────────────────────────────────────────────────────
  if (isShoppingMode) {
    return (
      <ShoppingModeOverlay
        filteredItems={shoppingModeItems}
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
            <ShoppingListItem 
              key={item.id} 
              item={item} 
              onToggleCheck={onToggleCheck} 
              onDeleteItem={onDeleteItem}
            />
          ))}
        </div>
      ) : (
        <div className="empty-state">
          <div className="empty-state-icon">🛒</div>
          <p>{t('list.emptyState')}</p>
        </div>
      )}

      <AddItemModal
        isOpen={isModalOpen}
        onClose={() => setIsModalOpen(false)}
        profileId={profileId}
        selectedListName={selectedListName}
        onSuccess={() => {
          setIsModalOpen(false);
          onReload();
        }}
      />

      <ImportFromMealPlanModal
        isOpen={isImportModalOpen}
        onClose={() => setIsImportModalOpen(false)}
        profileId={profileId}
        selectedListName={selectedListName}
        onSuccess={() => {
          setIsImportModalOpen(false);
          onReload();
        }}
      />
    </div>
  );
});
