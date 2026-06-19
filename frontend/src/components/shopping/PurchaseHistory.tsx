import { useState } from 'react';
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
    } catch (err: any) {
      alert(t('history.editError') + err.message);
    }
  }

  const [showHistory, setShowHistory] = useState(false);

  return (
    <div>
      <div className="flex gap-sm" style={{ marginBottom: 'var(--space-md)', flexWrap: 'wrap' }}>
        <Button variant="primary" style={{ flex: 1, whiteSpace: 'nowrap' }} onClick={() => setIsNfceModalOpen(true)}>
          {t('history.registerPurchase')}
        </Button>
        <Button variant="secondary" style={{ flex: 1, whiteSpace: 'nowrap' }} onClick={() => setShowHistory(!showHistory)}>
          {showHistory ? t('history.hideHistory') : t('history.showHistory')}
        </Button>
      </div>

      {showHistory && (
        <>
          {Object.keys(groupedPurchases).length > 0 ? (
            <div className="flex flex-col gap-md">
              {Object.entries(groupedPurchases).map(([dateStr, itemsList]) => {
                const dayTotal = itemsList.reduce((sum, item) => sum + ((item.price || 0) * (item.quantity || 1)), 0);
                return (
                  <div key={dateStr} className="glass-card" style={{ padding: 'var(--space-md)' }}>
                    <div className="flex justify-between items-center" style={{ borderBottom: '1px solid rgba(255, 255, 255, 0.05)', paddingBottom: 8, marginBottom: 8 }}>
                      <span style={{ fontWeight: 'bold', fontSize: '1.05rem' }}>📅 {dateStr}</span>
                      <span style={{ color: 'var(--accent-success)', fontWeight: 'bold', fontSize: '1.05rem' }}>{t('history.total')} {formatCurrency(dayTotal)}</span>
                    </div>

                    <div className="flex flex-col gap-sm">
                      {itemsList.map(item => (
                        <div key={item.id} className="flex justify-between items-center" style={{ padding: '6px 0', borderBottom: '1px solid rgba(255,255,255,0.02)' }}>
                          {editingHistoryItemId === item.id ? (
                            <div className="flex flex-col gap-xs" style={{ width: '100%', background: 'var(--bg-secondary)', padding: '8px', borderRadius: 'var(--border-radius-sm)' }}>
                              <div className="grid grid-2" style={{ gap: '6px' }}>
                                <input type="text" value={editHistoryName} onChange={e => setEditHistoryName(e.target.value)} placeholder={t('history.namePlaceholder')} style={{ padding: '6px', fontSize: '0.85rem' }} />
                                <input type="text" value={editHistoryPrice} onChange={e => setEditHistoryPrice(e.target.value)} placeholder={t('history.pricePlaceholder')} style={{ padding: '6px', fontSize: '0.85rem' }} />
                              </div>
                              <div className="grid grid-2" style={{ gap: '6px' }}>
                                <input type="text" value={editHistoryQuantity} onChange={e => setEditHistoryQuantity(e.target.value)} placeholder={t('history.qtyPlaceholder')} style={{ padding: '6px', fontSize: '0.85rem' }} />
                                <input type="text" value={editHistoryUnit} onChange={e => setEditHistoryUnit(e.target.value)} placeholder={t('history.unitPlaceholder')} style={{ padding: '6px', fontSize: '0.85rem' }} />
                              </div>
                              <div className="flex gap-xs" style={{ marginTop: 6 }}>
                                <Button variant="primary" size="sm" onClick={() => handleSaveHistoryEdit(item)}>{t('common:action.save')}</Button>
                                <Button variant="secondary" size="sm" onClick={() => setEditingHistoryItemId(null)}>{t('common:action.cancel')}</Button>
                              </div>
                            </div>
                          ) : (
                            <>
                              <div>
                                <span style={{ textTransform: 'capitalize', fontWeight: '500' }}>{item.name}</span>
                                <span style={{ color: 'var(--text-secondary)', marginLeft: 6 }}>({item.quantity} {item.unit})</span>
                              </div>
                              <div className="flex items-center gap-sm">
                                <span style={{ color: 'var(--accent-success)', fontWeight: 'bold' }}>
                                  {formatCurrency((item.price || 0) * (item.quantity || 1))}
                                  <span style={{ fontSize: '0.75rem', color: 'var(--text-secondary)', fontWeight: 'normal', marginLeft: 4 }}>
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
                                <Button variant="danger" size="sm" style={{ minWidth: 0 }} onClick={() => onDeleteItem(item.id!)}>✕</Button>
                              </div>
                            </>
                          )}
                        </div>
                      ))}
                    </div>
                  </div>
                );
              })}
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
