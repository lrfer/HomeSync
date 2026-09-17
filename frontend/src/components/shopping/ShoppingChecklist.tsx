import { useState, memo } from 'react';
import { ShoppingItem, Tag } from '../../types';
import { ActionRow, Button } from '../ui';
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
    <div className="list-row list-row--card list-row--accent">
      <div className="list-row-main">
        <h4 className="list-row-title">
          <span className="text-capitalize text-truncate">{item.name}</span>
          <span className="text-secondary font-medium text-sm">({item.quantity} {item.unit})</span>
        </h4>
        {tagLabel && (
          <div className="list-row-meta">
            <span className="tag"># {tagLabel}</span>
          </div>
        )}
      </div>
      <div className="list-row-actions">
        {item.price != null ? (
          <span className="font-bold text-success text-sm">{formatCurrency(item.price)}</span>
        ) : (
          <span className="text-xs text-secondary italic">{t('checklist.payLater')}</span>
        )}
        <Button variant="danger" size="sm" className="btn-icon" onClick={() => onDeleteItem(item.id!)} aria-label={t('common:action.delete')}>✕</Button>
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

  // O modal de novo item é renderizado nos DOIS modos: antes ficava só no ramo normal, então o
  // "+" do modo compras mudava o estado e nada aparecia na tela.
  const addItemModal = (
    <AddItemModal
      isOpen={isModalOpen}
      onClose={() => setIsModalOpen(false)}
      profileId={profileId}
      scopeTagId={scopeTagId}
      onSuccess={() => {
        setIsModalOpen(false);
        onReload();
      }}
    />
  );

  // ── SHOPPING MODE ─────────────────────────────────────────────────────────
  if (isShoppingMode) {
    return (
      <>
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
        {addItemModal}
      </>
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

      <ActionRow className="mb-md">
        <Button variant="secondary" onClick={() => setIsImportModalOpen(true)}>
          {t('checklist.importWeek')}
        </Button>
        <Button variant="primary" onClick={() => setIsModalOpen(true)}>
          {t('checklist.newItem')}
        </Button>
        <Button variant="success" onClick={() => setIsShoppingMode(true)}>
          🛒 {t('checklist.startShopping')}
        </Button>
      </ActionRow>

      {loading ? (
        <div className="skeleton w-full u-height-300" />
      ) : listItems.length > 0 ? (
        <div className="stack">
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

      {addItemModal}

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
