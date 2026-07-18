import { useState, useMemo } from 'react';
import { GroupedVirtuoso } from 'react-virtuoso';
import { shoppingApi } from '../../services/api';
import { ShoppingItem, PurchaseRecord } from '../../types';
import { useEffect } from 'react';
import { useSnackbar } from '../../context/SnackbarContext';
import { showMessage } from '../../utils/showMessage';
import { NfceImportModal } from './NfceImportModal';
import { Button } from '../ui';
import { useTranslation } from 'react-i18next';
import { formatCurrency } from '../../i18n/format';
import { useNavigate } from 'react-router-dom';

interface PurchaseHistoryProps {
  profileId: string | null;
  selectedListName: string;
  onReload: () => void;
}

export function PurchaseHistory({ profileId, selectedListName, onReload }: PurchaseHistoryProps) {
  const navigate = useNavigate();
  const { showSnackbar } = useSnackbar();
  const { t } = useTranslation(['shopping', 'common']);
  const alert = (msg: string) => showMessage(showSnackbar, msg);

  const [purchases, setPurchases] = useState<PurchaseRecord[]>([]);
  const [loading, setLoading] = useState(false);

  const [fromDate, setFromDate] = useState(() => {
    const today = new Date();
    const startOfMonth = new Date(today.getFullYear(), today.getMonth(), 1);
    return startOfMonth.toISOString().split('T')[0];
  });
  const [toDate, setToDate] = useState(() => new Date().toISOString().split('T')[0]);

  const loadPurchases = async () => {
    setLoading(true);
    try {
      const data = await shoppingApi.getPurchases(fromDate, toDate);
      setPurchases(data || []);
    } catch (err: unknown) {
      console.error('Error loading purchases', err);
    }
    setLoading(false);
  };

  const [isNfceModalOpen, setIsNfceModalOpen] = useState(false);
  const [showHistory, setShowHistory] = useState(false);

  useEffect(() => {
    if (showHistory) {
      loadPurchases();
    }
  }, [showHistory, fromDate, toDate, profileId]);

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
          <div className="glass-card u-p-md u-mb-md">
            <div className="grid grid-2 u-gap-md u-align-items-end">
              <div>
                <label className="form-label">{t('history.startDate', 'Data Inicial')}</label>
                <input type="date" value={fromDate} onChange={(e) => setFromDate(e.target.value)} />
              </div>
              <div>
                <label className="form-label">{t('history.endDate', 'Data Final')}</label>
                <input type="date" value={toDate} onChange={(e) => setToDate(e.target.value)} />
              </div>
            </div>
          </div>
          {loading ? (
             <div className="skeleton u-w-full u-height-200" />
          ) : purchases.length > 0 ? (
            <div className="flex flex-col gap-md" style={{ height: '600px', backgroundColor: 'var(--bg-card)' }}>
              <GroupedVirtuoso
                groupCounts={purchases.map(r => r.items.length)}
                groupContent={(index) => {
                  const record = purchases[index];
                  const dateStr = new Date(record.purchasedAt).toLocaleDateString('pt-BR');
                  return (
                    <div className="flex justify-between items-center u-mb-2 border-bottom-light u-padding-bottom-8 u-padding-top-8 u-background-bg-secondary">
                      <span className="u-font-bold u-font-size-1-05rem u-margin-left-8">📅 {dateStr} - {record.scopeName || 'Geral'}</span>
                      <div className="flex gap-sm items-center u-margin-right-8">
                        <Button variant="secondary" size="sm" onClick={() => navigate('/shoppinglist/reconcile', { state: { record } })}>
                          {t('history.reconcile', 'Conciliar')}
                        </Button>
                        <span className="u-text-success u-font-bold u-font-size-1-05rem">{t('history.total')} {formatCurrency(record.totalSpent)}</span>
                      </div>
                    </div>
                  );
                }}
                itemContent={(index, groupIndex) => {
                  const record = purchases[groupIndex];
                  let localIndex = index;
                  for (let i = 0; i < groupIndex; i++) {
                     localIndex -= purchases[i].items.length;
                  }
                  const item = record.items[localIndex];
                  if (!item) return <div />;

                  return (
                    <div className="glass-card u-p-md u-mb-2">
                        <div className="flex justify-between items-center u-padding-6px-0 border-bottom-light-subtle">
                          <>
                            <div>
                              <span className="u-font-medium u-text-transform-capitalize">{item.name}</span>
                              <span className="u-text-secondary u-margin-left-6">({item.quantity} {item.unit})</span>
                              {!item.wasPlanned && (
                                <span className="u-text-xs u-text-secondary u-margin-left-6">
                                  ({t('history.unplanned', 'Fora da lista')})
                                </span>
                              )}
                            </div>
                            <div className="flex items-center gap-sm">
                              <span className="u-text-success u-font-bold">
                                {formatCurrency((item.price || 0) * (item.quantity || 1))}
                                <span className="u-text-xs u-text-secondary u-font-weight-normal u-margin-left-4">
                                  {`(${formatCurrency(item.price || 0)}/un)`}
                                </span>
                              </span>
                            </div>
                          </>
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
