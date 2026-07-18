import { useState, memo } from 'react';
import { ShoppingItem, Tag } from '../../types';
import { Button } from '../ui';
import { useTranslation } from 'react-i18next';
import { formatCurrency } from '../../i18n/format';
import { ShoppingModeOverlay } from './ShoppingModeOverlay';
import { TagScopeBar } from './TagScopeBar';
import { AddItemModal } from './AddItemModal';
import { ImportFromMealPlanModal } from './ImportFromMealPlanModal';

// A lista é só "o que comprar": marcar item acontece EXCLUSIVAMENTE no modo compras
// (Start Shopping). Antes havia um checkbox aqui, criando dois mecanismos paralelos de marcar
// como comprado que não conversavam entre si.
const ShoppingListItem = memo(({
  item,
  tagLabel,
  onDeleteItem
}: {
  item: ShoppingItem,
  tagLabel?: string,
  onDeleteItem: (id: string) => void
}) => {
  const { t } = useTranslation(['shopping', 'common']);
  return (
    <div className="glass-card flex justify-between items-center u-padding-space-sm-space-md u-border-left-4px-solid-accent-primary u-transition-all-0-2s-ease">
      <div className="flex items-center gap-md u-flex-1">
        <div>
          <span className="u-font-semibold u-text-transform-capitalize">{item.name}</span>
          <span className="u-text-secondary u-text-base u-margin-left-8">({item.quantity} {item.unit})</span>
          {tagLabel && (
            <div className="u-flex u-mt-1 u-gap-4">
              <span className="tag"># {tagLabel}</span>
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
  /** Itens da LISTA — o que ainda falta comprar (a lista não marca; quem marca é o modo compras). */
  listItems: ShoppingItem[];
  /** Itens do MODO COMPRAS — inclui os já marcados, que ficam riscados para os dois compradores. */
  shoppingModeItems: ShoppingItem[];
  loading: boolean;
  tags: Tag[];
  scopeTagId: string | null;
  rootIdOfScope: string | null;
  subtags: Tag[];
  scopeName: string;
  /** Sem subtags e com uma principal só, não há escolha a fazer: entra direto na compra. */
  hasScopeChoice: boolean;
  hasCoShoppers: boolean;
  onScopeChange: (tagId: string | null) => void;
  onToggleCheck: (item: ShoppingItem, isChecked: boolean) => Promise<void>;
  onDeleteItem: (id: string) => void;
  profileId: string | null;
  onReload: () => void;
  onFinishShoppingFromMode: (checkedIds: Set<string>, removeUnchecked: boolean, onSuccess: () => void) => void;
}

export const ShoppingChecklist = memo(function ShoppingChecklist({
  listItems,
  shoppingModeItems,
  loading,
  tags,
  scopeTagId,
  rootIdOfScope,
  subtags,
  scopeName,
  hasScopeChoice,
  hasCoShoppers,
  onScopeChange,
  onToggleCheck,
  onDeleteItem,
  profileId,
  onReload,
  onFinishShoppingFromMode,
}: ShoppingChecklistProps) {
  const { t } = useTranslation(['shopping', 'common']);

  const [isShoppingMode, setIsShoppingMode] = useState(false);
  const [isModalOpen, setIsModalOpen] = useState(false);
  const [isImportModalOpen, setIsImportModalOpen] = useState(false);

  const tagNameById = new Map<string, string>();
  tags.forEach(root => {
    tagNameById.set(root.id, root.name);
    root.children?.forEach(child => tagNameById.set(child.id, `${root.name}/${child.name}`));
  });

  // ── SHOPPING MODE ─────────────────────────────────────────────────────────
  if (isShoppingMode) {
    return (
      <ShoppingModeOverlay
        items={shoppingModeItems}
        scopeName={scopeName}
        subtags={subtags}
        hasCoShoppers={hasCoShoppers}
        onToggleCheck={onToggleCheck}
        onFinishShoppingFromMode={(checkedIds, removeUnchecked, onSuccess) =>
          onFinishShoppingFromMode(checkedIds, removeUnchecked, () => {
            onSuccess();
            setIsShoppingMode(false);
          })}
        onExitMode={() => setIsShoppingMode(false)}
        onQuickAdd={() => setIsModalOpen(true)}
      />
    );
  }

  // ── NORMAL MODE ───────────────────────────────────────────────────────────
  return (
    <div>
      {/* Faixa de escopo: só aparece quando há de fato o que escolher (Fase 5.1). */}
      {hasScopeChoice && (
        <TagScopeBar
          tags={tags}
          scopeTagId={scopeTagId}
          rootIdOfScope={rootIdOfScope}
          subtags={subtags}
          onSelect={onScopeChange}
        />
      )}

      <div className="flex justify-between items-center u-mb-md u-flex-wrap u-gap-sm">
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
      ) : listItems.length > 0 ? (
        <div className="flex flex-col gap-sm">
          {listItems.map(item => (
            <ShoppingListItem
              key={item.id}
              item={item}
              tagLabel={item.tagId ? tagNameById.get(item.tagId) : undefined}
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
        scopeTagId={scopeTagId}
        autoMarkPurchased={isShoppingMode}
        onSuccess={() => {
          setIsModalOpen(false);
          onReload();
        }}
      />

      <ImportFromMealPlanModal
        isOpen={isImportModalOpen}
        onClose={() => setIsImportModalOpen(false)}
        profileId={profileId}
        scopeTagId={scopeTagId}
        onSuccess={() => {
          setIsImportModalOpen(false);
          onReload();
        }}
      />
    </div>
  );
});
