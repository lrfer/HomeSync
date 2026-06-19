import { useState, useEffect } from 'react';
import { ShoppingItem } from '../../types';
import { Modal } from '../Modal';
import { Button } from '../ui';
import { useTranslation } from 'react-i18next';
import { useShoppingOverlay } from '../../hooks/useShoppingOverlay';

interface ShoppingModeOverlayProps {
  filteredItems: ShoppingItem[];
  selectedListName: string;
  onReload: () => void;
  onToggleCheck: (item: ShoppingItem) => Promise<void>;
  onFinishShoppingFromMode: (checkedIds: Set<string>, onSuccess: () => void) => void;
  onExitMode: () => void;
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

function ShoppingModeItem({
  item,
  isLocallyChecked,
  isPrimary,
  onTap
}: {
  item: ShoppingItem;
  isLocallyChecked: boolean;
  isPrimary: boolean;
  onTap: () => void;
}) {
  const { t } = useTranslation('shopping');
  return (
    <div
      onClick={onTap}
      style={{
        display: 'flex', alignItems: 'center', justifyContent: 'space-between',
        padding: '12px 16px', borderBottom: '1px solid var(--border-color)',
        background: isLocallyChecked ? 'var(--bg-secondary)' : 'var(--bg-primary)',
        opacity: isLocallyChecked ? 0.6 : 1, transition: 'all 0.2s ease', cursor: 'pointer', userSelect: 'none',
      }}
    >
      <div style={{ display: 'flex', alignItems: 'center', gap: 12 }}>
        <div style={{
          width: 24, height: 24, borderRadius: '50%',
          border: `2px solid ${isLocallyChecked ? 'var(--success)' : 'var(--border-color)'}`,
          display: 'flex', alignItems: 'center', justifyContent: 'center',
          background: isLocallyChecked ? 'var(--success)' : 'transparent',
        }}>
          {isLocallyChecked && <span style={{ color: '#fff', fontSize: '12px' }}>✓</span>}
        </div>
        <div style={{ display: 'flex', flexDirection: 'column' }}>
          <span style={{ fontWeight: '500', fontSize: '1rem', textDecoration: isLocallyChecked ? 'line-through' : 'none' }}>
            {item.name}
          </span>
          {!isPrimary && <span style={{ fontSize: '0.72rem', color: 'var(--text-secondary)' }}>{t('mode.alsoIn')} {getItemTags(item).join(', ')}</span>}
        </div>
      </div>
      <div style={{ fontWeight: '600', color: 'var(--text-secondary)' }}>
        {item.quantity} {item.unit}
      </div>
    </div>
  );
}

function ShoppingDrawer({
  tag,
  items,
  checkedIds,
  isOpen,
  onToggle,
  onTap,
}: {
  tag: string;
  items: ShoppingItem[];
  checkedIds: Set<string>;
  isOpen: boolean;
  onToggle: () => void;
  onTap: (id: string) => void;
}) {
  const rows = getDrawerItems(items, tag, checkedIds);
  if (rows.length === 0) return null;
  const doneInGroup = rows.filter(r => r.isLocallyChecked).length;

  return (
    <div className="shopping-drawer">
      <div className="shopping-drawer-header" onClick={onToggle}>
        <span>{tag}</span>
        <div style={{ display: 'flex', alignItems: 'center', gap: 8 }}>
          {doneInGroup > 0 ? (
            <span style={{ fontSize: '0.72rem', color: 'var(--success)', fontWeight: '600' }}>
              {doneInGroup}/{rows.length} ✓
            </span>
          ) : (
            <span style={{ fontSize: '0.72rem', color: 'var(--text-secondary)' }}>{rows.length}</span>
          )}
          <span style={{
            fontSize: '0.72rem', color: 'var(--text-secondary)',
            display: 'inline-block', transition: 'transform 0.2s',
            transform: isOpen ? 'rotate(180deg)' : undefined,
          }}>▼</span>
        </div>
      </div>

      {isOpen && (
        <div className="shopping-drawer-body">
          {rows.map(({ item, isPrimary, isLocallyChecked }) => (
            <ShoppingModeItem
              key={`${item.id}-${tag}`}
              item={item}
              isLocallyChecked={isLocallyChecked}
              isPrimary={isPrimary}
              onTap={() => onTap(item.id!)}
            />
          ))}
        </div>
      )}
    </div>
  );
}

export function ShoppingModeOverlay({
  filteredItems,
  selectedListName,
  onReload,
  onToggleCheck,
  onFinishShoppingFromMode,
  onExitMode
}: ShoppingModeOverlayProps) {
  const { t } = useTranslation(['shopping', 'common']);

  const [openDrawers, setOpenDrawers] = useState<Record<string, boolean>>({});
  const isDrawerOpen = (tag: string) => openDrawers[tag] !== false;
  const toggleDrawer = (tag: string) =>
    setOpenDrawers(prev => ({ ...prev, [tag]: !isDrawerOpen(tag) }));

  const {
    checkedIds, showExitModal, setShowExitModal, markingBought,
    handleShoppingTap, handleExitPress, handleConfirmExit, finish,
  } = useShoppingOverlay({ filteredItems, onToggleCheck, onFinishShoppingFromMode, onReload, onExitMode });

  useEffect(() => {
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
  }, []);

  const checkedCount = checkedIds.size;
  const tags = getUniqueTags(filteredItems);

  return (
    <div className="shopping-mode">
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

      <div style={{ height: 3, background: 'var(--bg-secondary)', flexShrink: 0 }}>
        <div style={{
          height: '100%',
          width: `${filteredItems.length > 0 ? (checkedCount / filteredItems.length) * 100 : 0}%`,
          background: 'var(--gradient-accent)',
          transition: 'width 0.3s ease',
        }} />
      </div>

      <div className="shopping-mode-body">
        {filteredItems.length === 0 ? (
          <div className="empty-state"><div className="empty-state-icon">🛒</div><p>{t('list.empty')}</p></div>
        ) : (
          tags.map(tag => (
            <ShoppingDrawer
              key={tag}
              tag={tag}
              items={filteredItems}
              checkedIds={checkedIds}
              isOpen={isDrawerOpen(tag)}
              onToggle={() => toggleDrawer(tag)}
              onTap={handleShoppingTap}
            />
          ))
        )}
      </div>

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
        <Button variant="primary" size="lg" onClick={finish} disabled={markingBought} style={{ flex: 1 }}>
          {t('list.finishList')}
        </Button>
      </div>
    </div>
  );
}
