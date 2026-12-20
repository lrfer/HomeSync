import { useState, useMemo, useRef } from 'react';
import { ShoppingItem, Tag } from '../../types';
import { Button, Dialog } from '../ui';
import { useTranslation, Trans } from 'react-i18next';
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

  const cls = [
    'shopping-mode-row',
    dimmed ? 'shopping-mode-row--done' : '',
    isGhost ? 'shopping-mode-row--ghost' : '',
  ].filter(Boolean).join(' ');

  return (
    // D8: o fantasma é histórico da sessão, não algo em que se possa tocar.
    <div className={cls} onClick={isGhost ? undefined : onTap} role="button" aria-pressed={isChecked}>
      <div className="shopping-mode-row-main">
        <div className={`shopping-mode-check ${dimmed ? 'shopping-mode-check--on' : ''}`}>
          {isPending ? '…' : dimmed ? '✓' : ''}
        </div>
        <div className="shopping-mode-row-text">
          <span className="shopping-mode-row-name">{item.name}</span>
          {isGhost && (
            <span className="shopping-mode-row-sub">
              {ghostBy ? t('mode.finishedBy', { name: ghostBy }) : t('mode.finishedByOther')}
            </span>
          )}
        </div>
      </div>
      <div className="shopping-mode-row-qty">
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
        <span className="text-truncate">{title}</span>
        <div className="shopping-drawer-meta">
          {doneInGroup > 0 ? (
            <span className="font-semibold text-success">{doneInGroup}/{rows.length} ✓</span>
          ) : (
            <span>{rows.length}</span>
          )}
          <span className={`shopping-drawer-chevron ${isOpen ? 'shopping-drawer-chevron--open' : ''}`}>▼</span>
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
        <div className="shopping-mode-scope">
          <div className="shopping-mode-scope-name">🛒 {scopeName}</div>
          <div className="shopping-mode-scope-meta">
            <span>{t('mode.boughtCount', { checked: checkedCount, total })}</span>
            {checkedCount > 0 && <span className="italic">{t('mode.doubleTapHint')}</span>}
          </div>
        </div>
        <Button variant="secondary" size="sm" className="shrink-0" onClick={handleExitPress}>
          {t('mode.exit')}
        </Button>
      </div>

      <div className="shopping-mode-progress">
        <div
          className="shopping-mode-progress-bar"
          style={{ width: `${total > 0 ? (checkedCount / total) * 100 : 0}%` }}
        />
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

      <Dialog
        open={showFinishModal}
        onClose={() => setShowFinishModal(false)}
        title={t('finishModal.title')}
        variant="center"
        showClose={false}
        footer={
          uncheckedCount > 0 ? (
            <div className="stack">
              {/* Manter é o padrão: apagar o que ninguém comprou faz a pessoa perder a lista. */}
              <Button variant="primary" onClick={() => confirmFinish(false)}>
                {t('finishModal.keepUnchecked')}
              </Button>
              {!hasCoShoppers && (
                <Button variant="danger" onClick={() => confirmFinish(true)}>
                  {t('finishModal.removeUnchecked')}
                </Button>
              )}
              <Button variant="secondary" onClick={() => setShowFinishModal(false)}>
                {t('common:action.cancel')}
              </Button>
            </div>
          ) : (
            <div className="action-row">
              <Button variant="secondary" onClick={() => setShowFinishModal(false)}>
                {t('common:action.cancel')}
              </Button>
              <Button variant="primary" onClick={() => confirmFinish(false)}>
                {t('list.finishList')}
              </Button>
            </div>
          )
        }
      >
        <p className="m-0"><Trans i18nKey="mode.exitModalMarked" ns="shopping" count={checkedCount} values={{ count: checkedCount }} components={{ strong: <strong /> }} /></p>
        {uncheckedCount > 0 && (
          <p className="text-sm text-secondary mt-sm m-0">
            {t('finishModal.pendingMessage', { count: uncheckedCount })}
          </p>
        )}
        {uncheckedCount > 0 && hasCoShoppers && (
          <p className="text-sm text-secondary mt-sm m-0">{t('finishModal.coShopperWarning')}</p>
        )}
      </Dialog>

      <div className="shopping-mode-footer">
        {/* Dentro do rodapé de propósito: assim o "+" flutua SEMPRE logo acima da barra, qualquer
            que seja a altura dela (fonte do sistema aumentada, área segura do aparelho). */}
        {onQuickAdd && (
          <button
            type="button"
            className="floating-action-btn"
            onClick={onQuickAdd}
            aria-label={t('checklist.newItem')}
          >
            <span className="floating-action-btn-icon">+</span>
          </button>
        )}
        <Button variant="primary" size="lg" onClick={openFinish} className="grow">
          {t('list.finishList')}
        </Button>
      </div>
    </div>
  );
}
