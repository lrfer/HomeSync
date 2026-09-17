import { useState, useEffect, useCallback } from 'react';
import { GroupedVirtuoso } from 'react-virtuoso';
import { shoppingApi } from '../../services/api';
import { PurchaseRecord } from '../../types';
import { NfceImportModal } from './NfceImportModal';
import { ActionRow, Button, FormField } from '../ui';
import { useTranslation } from 'react-i18next';
import { formatCurrency } from '../../i18n/format';
import { useNavigate } from 'react-router-dom';
import { startOfMonthString, toLocalDateString } from '../../utils/localDate';

interface PurchaseHistoryProps {
  profileId: string | null;
  /** Escopo (tag) atual — a compra registrada por nota entra nele. */
  scopeTagId: string | null;
  onReload: () => void;
}

export function PurchaseHistory({ profileId, scopeTagId, onReload }: PurchaseHistoryProps) {
  const navigate = useNavigate();
  const { t } = useTranslation(['shopping', 'common']);

  const [purchases, setPurchases] = useState<PurchaseRecord[]>([]);
  const [loading, setLoading] = useState(false);

  const [fromDate, setFromDate] = useState(() => startOfMonthString());
  const [toDate, setToDate] = useState(() => toLocalDateString());

  const loadPurchases = useCallback(async () => {
    setLoading(true);
    try {
      const data = await shoppingApi.getPurchases(fromDate, toDate);
      setPurchases(data || []);
    } catch (err: unknown) {
      console.error('Error loading purchases', err);
    }
    setLoading(false);
  }, [fromDate, toDate]);

  const [isNfceModalOpen, setIsNfceModalOpen] = useState(false);
  const [showHistory, setShowHistory] = useState(false);

  useEffect(() => {
    if (showHistory) {
      loadPurchases();
    }
  }, [showHistory, loadPurchases, profileId]);

  return (
    <div>
      <ActionRow className="mb-md">
        <Button variant="primary" onClick={() => setIsNfceModalOpen(true)}>
          {t('history.registerPurchase')}
        </Button>
        <Button variant="secondary" onClick={() => setShowHistory(!showHistory)}>
          {showHistory ? t('history.hideHistory') : t('history.showHistory')}
        </Button>
      </ActionRow>

      {showHistory && (
        <>
          <div className="glass-card p-md mb-md">
            <div className="form-row form-row--2">
              <FormField label={t('history.startDate', 'Data Inicial')}>
                <input type="date" value={fromDate} onChange={(e) => setFromDate(e.target.value)} />
              </FormField>
              <FormField label={t('history.endDate', 'Data Final')}>
                <input type="date" value={toDate} onChange={(e) => setToDate(e.target.value)} />
              </FormField>
            </div>
          </div>
          {loading ? (
             <div className="skeleton w-full u-height-200" />
          ) : purchases.length > 0 ? (
            <div className="glass-card" style={{ height: 600, padding: 0, overflow: 'hidden' }}>
              <GroupedVirtuoso
                groupCounts={purchases.map(r => r.items.length)}
                groupContent={(index) => {
                  const record = purchases[index];
                  const dateStr = new Date(record.purchasedAt).toLocaleDateString('pt-BR');
                  return (
                    <div className="row row--between row--wrap p-sm" style={{ background: 'var(--bg-secondary)', borderBottom: 'var(--border-subtle)' }}>
                      <span className="font-bold text-base text-truncate">📅 {dateStr} · {record.scopeName || 'Geral'}</span>
                      <div className="row">
                        <Button variant="secondary" size="sm" onClick={() => navigate('/shoppinglist/reconcile', { state: { record } })}>
                          {t('history.reconcile', 'Conciliar')}
                        </Button>
                        <span className="text-success font-bold text-sm">{t('history.total')} {formatCurrency(record.totalSpent)}</span>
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
                    <div className="list-row" style={{ padding: 'var(--space-sm) var(--space-md)' }}>
                      <div className="list-row-main">
                        <div className="list-row-title">
                          <span className="text-capitalize">{item.name}</span>
                          <span className="text-secondary font-medium text-sm">({item.quantity} {item.unit})</span>
                          {!item.wasPlanned && (
                            <span className="tag tag-warning">{t('history.unplanned', 'Fora da lista')}</span>
                          )}
                        </div>
                      </div>
                      <div className="list-row-actions">
                        <span className="text-success font-bold text-sm text-right">
                          {formatCurrency((item.price || 0) * (item.quantity || 1))}
                          <span className="text-xs text-secondary" style={{ display: 'block', fontWeight: 400 }}>
                            {`(${formatCurrency(item.price || 0)}/un)`}
                          </span>
                        </span>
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
        scopeTagId={scopeTagId}
        onReload={() => { onReload(); if (showHistory) loadPurchases(); }}
      />
    </div>
  );
}
