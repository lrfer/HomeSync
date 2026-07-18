import { useState, useEffect, useMemo, useRef } from 'react';
import { ShoppingItem, Tag } from '../../types';
import { Modal } from '../Modal';
import { Button } from '../ui';
import { useTranslation } from 'react-i18next';
import { useShoppingOverlay, OverlayRow } from '../../hooks/useShoppingOverlay';

interface ShoppingModeOverlayProps {
  /** Itens do escopo, incluindo os já marcados por qualquer comprador. */
  items: ShoppingItem[];
  scopeName: string;
  /** Subtags do escopo — definem os gavetões. Vazio ⇒ lista plana. */
  subtags: Tag[];
  /** Alguém mais está comprando agora? Se sim, "Remover não marcados" não é oferecido. */
  hasCoShoppers: boolean;
  onToggleCheck: (item: ShoppingItem, isChecked: boolean) => Promise<void>;
  onFinishShoppingFromMode: (checkedIds: Set<string>, removeUnchecked: boolean, onSuccess: () => void) => void;
  onExitMode: () => void;
  onQuickAdd?: () => void;
}

const NO_SUBTAG = '__none__';

function ShoppingModeItem({ row, onTap, isPending }: { row: OverlayRow; onTap: () => void; isPending: boolean }) {
  const { t } = useTranslation('shopping');
  const { item, isChecked, isGhost, ghostBy } = row;
  const dimmed = isChecked || isGhost;

  return (
    <div
      onClick={isGhost ? undefined : onTap}
      className="u-flex u-items-center u-justify-between"
      style={{
        padding: '12px 16px',
        borderBottom: '1px solid var(--border-color)',
        background: dimmed ? 'var(--bg-secondary)' : 'var(--bg-primary)',
        opacity: isGhost ? 0.45 : dimmed ? 0.6 : 1,
        transition: 'all 0.2s ease',
        // D8: o fantasma é histórico da sessão, não algo em que se possa tocar.
        cursor: isGhost ? 'default' : 'pointer',
        pointerEvents: isGhost ? 'none' : undefined,
        userSelect: 'none',
      }}
    >
      <div className="u-flex u-items-center u-gap-3">
        <div style={{
          width: 24, height: 24, borderRadius: '50%',
          border: `2px solid ${dimmed ? 'var(--success)' : 'var(--border-color)'}`,
          display: 'flex', alignItems: 'center', justifyContent: 'center',
          background: dimmed ? 'var(--success)' : 'transparent',
        }}>
          {isPending ? <span className="u-color-fff u-font-size-12px">…</span>
            : dimmed && <span className="u-color-fff u-font-size-12px">✓</span>}
        </div>
        <div className="u-flex u-flex-direction-column">
          <span className="u-font-medium u-text-base" style={{ textDecoration: dimmed ? 'line-through' : 'none' }}>
            {item.name}
          </span>
          {isGhost && (
            <span className="u-text-secondary u-font-size-0-72rem">
              {ghostBy ? t('mode.finishedBy', { name: ghostBy }) : t('mode.finishedByOther')}
            </span>
          )}
        </div>
      </div>
      <div className="u-font-semibold u-text-secondary">
        {item.quantity} {item.unit}
      </div>
    </div>
  );
}

function ShoppingDrawer({
  title, rows, isOpen, onToggle, onTap, pendingIds,
}: {
  title: string;
  rows: OverlayRow[];
  isOpen: boolean;
  onToggle: () => void;
  onTap: (item: ShoppingItem) => void;
  pendingIds: Set<string>;
}) {
  if (rows.length === 0) return null;
  const doneInGroup = rows.filter(r => r.isChecked || r.isGhost).length;

  return (
    <div className="shopping-drawer">
      <div className="shopping-drawer-header" onClick={onToggle}>
        <span>{title}</span>
        <div className="u-flex u-items-center u-gap-2">
          {doneInGroup > 0 ? (
            <span className="u-font-semibold u-font-size-0-72rem u-color-success">
              {doneInGroup}/{rows.length} ✓
            </span>
          ) : (
            <span className="u-text-secondary u-font-size-0-72rem">{rows.length}</span>
          )}
          <span className="u-text-secondary" style={{ fontSize: '0.72rem', display: 'inline-block', transition: 'transform 0.2s', transform: isOpen ? 'rotate(180deg)' : undefined }}>▼</span>
        </div>
      </div>

      {isOpen && (
        <div className="shopping-drawer-body">
          {rows.map(row => (
            <ShoppingModeItem
              key={row.item.id}
              row={row}
              isPending={pendingIds.has(row.item.id ?? '')}
              onTap={() => onTap(row.item)}
            />
          ))}
        </div>
      )}
    </div>
  );
}

export function ShoppingModeOverlay({
  items,
  scopeName,
  subtags,
  hasCoShoppers,
  onToggleCheck,
  onFinishShoppingFromMode,
  onExitMode,
  onQuickAdd,
}: ShoppingModeOverlayProps) {
  const { t } = useTranslation(['shopping', 'common']);

  const [openDrawers, setOpenDrawers] = useState<Record<string, boolean>>({});
  const [showFinishModal, setShowFinishModal] = useState(false);
  const isDrawerOpen = (key: string) => openDrawers[key] !== false;
  const toggleDrawer = (key: string) =>
    setOpenDrawers(prev => ({ ...prev, [key]: !isDrawerOpen(key) }));

  // A escolha do modal precisa chegar ao `finish` sem recriar o callback a cada render.
  // Declarado ANTES do hook: o callback abaixo o lê no momento da chamada.
  const removeUncheckedRef = useRef(false);

  const {
    rows, checkedIds, uncheckedCount, pendingIds,
    handleShoppingTap, handleExitPress, finish,
  } = useShoppingOverlay({
    items,
    onToggleCheck,
    onFinishShoppingFromMode: (ids, onSuccess) =>
      onFinishShoppingFromMode(ids, removeUncheckedRef.current, onSuccess),
    onExitMode,
  });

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

  /**
   * Escopo = principal ⇒ um gavetão por subtag (+ "Sem subtag"). Escopo = subtag ⇒ lista plana.
   * Nunca mais de 2 níveis, então não há recursão aqui.
   */
  const drawers = useMemo(() => {
    if (subtags.length === 0) return null;
    const byTagId = new Map<string, OverlayRow[]>();
    rows.forEach(row => {
      const key = row.item.tagId && subtags.some(s => s.id === row.item.tagId) ? row.item.tagId : NO_SUBTAG;
      const bucket = byTagId.get(key);
      if (bucket) bucket.push(row); else byTagId.set(key, [row]);
    });

    const result = subtags
      .map(sub => ({ key: sub.id, title: sub.name, rows: byTagId.get(sub.id) ?? [] }))
      .filter(d => d.rows.length > 0);

    const loose = byTagId.get(NO_SUBTAG);
    if (loose?.length) result.push({ key: NO_SUBTAG, title: t('mode.noSubtag'), rows: loose });
    return result;
  }, [rows, subtags, t]);

  const checkedCount = checkedIds.size;
  const total = rows.length;

  const openFinish = () => {
    removeUncheckedRef.current = false;
    setShowFinishModal(true);
  };

  const confirmFinish = (removeUnchecked: boolean) => {
    removeUncheckedRef.current = removeUnchecked;
    setShowFinishModal(false);
    finish();
  };

  return (
    <div className="shopping-mode">
      <div className="shopping-mode-header">
        <div className="u-flex-1 u-min-width-0 u-padding-right-8px">
          <div className="u-font-weight-700 u-font-size-1-05rem u-overflow-hidden u-text-overflow-ellipsis u-white-space-nowrap">
            🛒 {scopeName}
          </div>
          <div className="u-text-secondary u-flex u-font-size-0-72rem u-margin-top-1 u-flex-direction-column u-gap-2px">
            <span>{t('mode.boughtCount', { checked: checkedCount, total })}</span>
            {checkedCount > 0 && (
              <span className="u-text-secondary u-font-style-italic u-font-size-0-65rem">
                {t('mode.doubleTapHint')}
              </span>
            )}
          </div>
        </div>
        <Button
          variant="secondary"
          size="sm"
          className="u-white-space-nowrap u-flex-shrink-0 u-height-28px"
          onClick={handleExitPress}
        >
          {t('mode.exit')}
        </Button>
      </div>

      <div className="u-height-3 u-background-bg-secondary u-flex-shrink-0">
        <div style={{
          height: '100%',
          width: `${total > 0 ? (checkedCount / total) * 100 : 0}%`,
          background: 'var(--gradient-accent)',
          transition: 'width 0.3s ease',
        }} />
      </div>

      <div className="shopping-mode-body">
        {rows.length === 0 ? (
          <div className="empty-state"><div className="empty-state-icon">🛒</div><p>{t('list.empty')}</p></div>
        ) : drawers ? (
          drawers.map(d => (
            <ShoppingDrawer
              key={d.key}
              title={d.title}
              rows={d.rows}
              isOpen={isDrawerOpen(d.key)}
              onToggle={() => toggleDrawer(d.key)}
              onTap={handleShoppingTap}
              pendingIds={pendingIds}
            />
          ))
        ) : (
          rows.map(row => (
            <ShoppingModeItem
              key={row.item.id}
              row={row}
              isPending={pendingIds.has(row.item.id ?? '')}
              onTap={() => handleShoppingTap(row.item)}
            />
          ))
        )}
      </div>

      <Modal
        isOpen={showFinishModal}
        onClose={() => setShowFinishModal(false)}
        title={t('finishModal.title')}
        center
      >
        <p className="u-mb-sm" dangerouslySetInnerHTML={{ __html: t('mode.exitModalMarked', { count: checkedCount }) }} />
        {uncheckedCount > 0 ? (
          <>
            <p className="u-text-sm u-text-secondary u-mb-md">
              {t('finishModal.pendingMessage', { count: uncheckedCount })}
            </p>
            <div className="flex flex-col gap-sm">
              {/* Manter é o padrão: apagar o que ninguém comprou faz a pessoa perder a lista. */}
              <Button variant="primary" onClick={() => confirmFinish(false)}>
                {t('finishModal.keepUnchecked')}
              </Button>
              {!hasCoShoppers && (
                <Button variant="danger" onClick={() => confirmFinish(true)}>
                  {t('finishModal.removeUnchecked')}
                </Button>
              )}
              {hasCoShoppers && (
                <p className="u-text-sm u-text-secondary">{t('finishModal.coShopperWarning')}</p>
              )}
              <Button variant="secondary" onClick={() => setShowFinishModal(false)}>
                {t('common:action.cancel')}
              </Button>
            </div>
          </>
        ) : (
          <div className="flex gap-md">
            <Button variant="secondary" className="u-flex-1" onClick={() => setShowFinishModal(false)}>
              {t('common:action.cancel')}
            </Button>
            <Button variant="primary" className="u-flex-1" onClick={() => confirmFinish(false)}>
              {t('list.finishList')}
            </Button>
          </div>
        )}
      </Modal>

      {onQuickAdd && (
        <button
          className="floating-action-btn"
          onClick={onQuickAdd}
          aria-label="Add item"
        >
          <span className="floating-action-btn-icon">+</span>
        </button>
      )}

      <div className="u-p-md u-flex u-background-bg-secondary u-border-top-1px-solid-border-color u-gap-8px u-flex-shrink-0">
        <Button variant="primary" size="lg" onClick={openFinish} className="u-flex-1">
          {t('list.finishList')}
        </Button>
      </div>
    </div>
  );
}
