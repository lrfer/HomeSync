import { useState, useMemo } from 'react';
import { GroupedVirtuoso } from 'react-virtuoso';
import { shoppingApi } from '../../services/api';
import { ShoppingItem } from '../../types';
import { useSnackbar } from '../../context/SnackbarContext';
import { showMessage } from '../../utils/showMessage';
import { NfceImportModal } from './NfceImportModal';
import { Button } from '../ui';
import { useTranslation } from 'react-i18next';
import { formatCurrency } from '../../i18n/format';

interface GroupedPurchases {
  [dateStr: string]: ShoppingItem[];
}

interface PurchaseHistoryProps {
  groupedPurchases: GroupedPurchases;
  profileId: string | null;
  selectedListName: string;
  onDeleteItem: (id: string) => void;
  onReload: () => void;
}

export function PurchaseHistory({ groupedPurchases, profileId, selectedListName, onDeleteItem, onReload }: PurchaseHistoryProps) {
  const { showSnackbar } = useSnackbar();
  const { t } = useTranslation(['shopping', 'common']);
  const alert = (msg: string) => showMessage(showSnackbar, msg);

  // NFC-e scanner state
  const [isNfceModalOpen, setIsNfceModalOpen] = useState(false);

  // History edit state
  const [editingHistoryItemId, setEditingHistoryItemId] = useState<string | null>(null);
  const [editHistoryName, setEditHistoryName] = useState('');
  const [editHistoryQuantity, setEditHistoryQuantity] = useState('');
  const [editHistoryUnit, setEditHistoryUnit] = useState('');
  const [editHistoryPrice, setEditHistoryPrice] = useState('');



  async function handleSaveHistoryEdit(item: ShoppingItem) {
    if (!editHistoryName.trim() || !item.id) return;
    const qty = parseFloat(String(editHistoryQuantity).replace(',', '.')) || 1;
    const priceVal = editHistoryPrice ? parseFloat(String(editHistoryPrice).replace(',', '.')) : null;

    try {
      await shoppingApi.update(item.id, {
        ...item,
        name: editHistoryName.trim().toLowerCase(),
        quantity: qty,
        unit: editHistoryUnit,
        price: priceVal
      });
      setEditingHistoryItemId(null);
      onReload();
    } catch (err: unknown) {
      alert(t('history.editError') + (err instanceof Error ? err.message : String(err)));
    }
  }

  const [showHistory, setShowHistory] = useState(false);

  return (
    <div>
      <div className="flex gap-sm u-mb-md u-flex-wrap">
        <Button variant="primary" className="u-flex-1 u-white-space-nowrap" onClick={() => setIsNfceModalOpen(true)}>
          {t('history.registerPurchase')}
        </Button>
        <Button variant="secondary" className="u-flex-1 u-white-space-nowrap" onClick={() => setShowHistory(!showHistory)}>
          {showHistory ? t('history.hideHistory') : t('history.showHistory')}
        </Button>
      </div>

      {showHistory && (
        <>
          {Object.keys(groupedPurchases).length > 0 ? (
            <div className="flex flex-col gap-md" style={{ height: '600px', backgroundColor: 'var(--bg-card)' }}>
              <GroupedVirtuoso
                groupCounts={Object.values(groupedPurchases).map(list => list.length)}
                groupContent={(index) => {
                  const dateStr = Object.keys(groupedPurchases)[index];
                  const itemsList = groupedPurchases[dateStr];
                  const dayTotal = itemsList.reduce((sum, item) => sum + ((item.price || 0) * (item.quantity || 1)), 0);
                  return (
                    <div className="flex justify-between items-center u-mb-2 border-bottom-light u-padding-bottom-8 u-padding-top-8 u-background-bg-secondary">
                      <span className="u-font-bold u-font-size-1-05rem u-margin-left-8">📅 {dateStr}</span>
                      <span className="u-text-success u-font-bold u-font-size-1-05rem u-margin-right-8">{t('history.total')} {formatCurrency(dayTotal)}</span>
                    </div>
                  );
                }}
                itemContent={(index, groupIndex) => {
                  const dateStr = Object.keys(groupedPurchases)[groupIndex];
                  const itemsList = groupedPurchases[dateStr];
                  let localIndex = index;
                  for (let i = 0; i < groupIndex; i++) {
                     localIndex -= Object.values(groupedPurchases)[i].length;
                  }
                  const item = itemsList[localIndex];
                  if (!item) return <div />;

                  return (
                    <div className="glass-card u-p-md u-mb-2">
                        <div className="flex justify-between items-center u-padding-6px-0 border-bottom-light-subtle">
                          {editingHistoryItemId === item.id ? (
                            <div className="flex flex-col gap-xs u-w-full u-background-bg-secondary u-padding-8px u-border-radius-border-radius-sm">
                              <div className="grid grid-2 u-gap-6px">
                                <input type="text" value={editHistoryName} onChange={e => setEditHistoryName(e.target.value)} placeholder={t('history.namePlaceholder')} className="u-text-sm u-padding-6px" />
                                <input type="text" value={editHistoryPrice} onChange={e => setEditHistoryPrice(e.target.value)} placeholder={t('history.pricePlaceholder')} className="u-text-sm u-padding-6px" />
                              </div>
                              <div className="grid grid-2 u-gap-6px">
                                <input type="text" value={editHistoryQuantity} onChange={e => setEditHistoryQuantity(e.target.value)} placeholder={t('history.qtyPlaceholder')} className="u-text-sm u-padding-6px" />
                                <input type="text" value={editHistoryUnit} onChange={e => setEditHistoryUnit(e.target.value)} placeholder={t('history.unitPlaceholder')} className="u-text-sm u-padding-6px" />
                              </div>
                              <div className="flex gap-xs u-margin-top-6">
                                <Button variant="primary" size="sm" onClick={() => handleSaveHistoryEdit(item)}>{t('common:action.save')}</Button>
                                <Button variant="secondary" size="sm" onClick={() => setEditingHistoryItemId(null)}>{t('common:action.cancel')}</Button>
                              </div>
                            </div>
                          ) : (
                            <>
                              <div>
                                <span className="u-font-medium u-text-transform-capitalize">{item.name}</span>
                                <span className="u-text-secondary u-margin-left-6">({item.quantity} {item.unit})</span>
                              </div>
                              <div className="flex items-center gap-sm">
                                <span className="u-text-success u-font-bold">
                                  {formatCurrency((item.price || 0) * (item.quantity || 1))}
                                  <span className="u-text-xs u-text-secondary u-font-weight-normal u-margin-left-4">
                                    {`(${formatCurrency(item.price || 0)}/un)`}
                                  </span>
                                </span>
                                <Button
                                  variant="secondary"
                                  size="sm"
                                  onClick={() => {
                                    setEditingHistoryItemId(item.id!);
                                    setEditHistoryName(item.name);
                                    setEditHistoryQuantity(String(item.quantity));
                                    setEditHistoryUnit(item.unit);
                                    setEditHistoryPrice(String(item.price || ''));
                                  }}
                                >
                                  ✏️
                                </Button>
                                <Button variant="danger" size="sm" className="u-min-width-0" onClick={() => onDeleteItem(item.id!)}>✕</Button>
                              </div>
                            </>
                          )}
                        </div>
                    </div>
                  );
                }}
              />
            </div>
          ) : (
            <div className="empty-state">
              <div className="empty-state-icon">🧾</div>
              <p>{t('history.emptyState')}</p>
            </div>
          )}
        </>
      )}

      <NfceImportModal
        isOpen={isNfceModalOpen}
        onClose={() => setIsNfceModalOpen(false)}
        profileId={profileId}
        selectedListName={selectedListName}
        onReload={onReload}
      />
    </div>
  );
}
