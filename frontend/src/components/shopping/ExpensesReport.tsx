import { useState, useEffect, useCallback } from 'react';
import { shoppingApi } from '../../services/api';
import { ShoppingItem } from '../../types';
import { Button } from '../ui';
import { useTranslation } from 'react-i18next';
import { formatCurrency } from '../../i18n/format';

interface ExpensesReportProps {
  profileId: string | null;
}

export function ExpensesReport({ profileId }: ExpensesReportProps) {
  const { t } = useTranslation(['shopping', 'common']);
  const [fromDate, setFromDate] = useState(() => {
    const today = new Date();
    const startOfMonth = new Date(today.getFullYear(), today.getMonth(), 1);
    return startOfMonth.toISOString().split('T')[0];
  });
  const [toDate, setToDate] = useState(() => new Date().toISOString().split('T')[0]);
  const [expensesData, setExpensesData] = useState<{ totalSpent: number; items: ShoppingItem[] }>({ totalSpent: 0, items: [] });
  const [loadingExpenses, setLoadingExpenses] = useState(false);

  const loadExpensesReport = useCallback(async () => {
    setLoadingExpenses(true);
    try {
      const data = await shoppingApi.getExpenses(fromDate, toDate);
      setExpensesData(data || { totalSpent: 0, items: [] });
    } catch (err: any) {
      console.error(t('expenses.loadError'), err);
    }
    setLoadingExpenses(false);
  }, [fromDate, toDate, t]);

  useEffect(() => {
    loadExpensesReport();
  }, [loadExpensesReport, profileId]);

  const expensesByTag: Record<string, number> = {};
  expensesData.items?.forEach(item => {
    const tag = item.tags?.[0] || 'geral';
    expensesByTag[tag] = (expensesByTag[tag] || 0) + (item.price || 0);
  });

  const [showReport, setShowReport] = useState(false);

  return (
    <div className="flex flex-col gap-lg">
      <Button
        variant="secondary"
        onClick={() => setShowReport(!showReport)}
        style={{ width: '100%' }}
      >
        {showReport ? t('expenses.hideReport') : t('expenses.showReport')}
      </Button>

      {showReport && (
        <div style={{ display: 'flex', flexDirection: 'column', gap: 'var(--space-lg)', animation: 'fadeIn 0.4s ease' }}>
          <div className="glass-card" style={{ padding: 'var(--space-md)' }}>
            <h3 style={{ marginBottom: 'var(--space-md)' }}>{t('expenses.filterPeriod')}</h3>
            <div className="grid grid-2" style={{ gap: 'var(--space-md)', alignItems: 'end' }}>
              <div>
                <label className="form-label">{t('expenses.startDate')}</label>
                <input type="date" value={fromDate} onChange={(e) => setFromDate(e.target.value)} />
              </div>
              <div>
                <label className="form-label">{t('expenses.endDate')}</label>
                <input type="date" value={toDate} onChange={(e) => setToDate(e.target.value)} />
              </div>
            </div>
          </div>

          {loadingExpenses ? (
            <div className="skeleton" style={{ height: 200, width: '100%' }} />
          ) : (
            <div className="expenses-grid">
              <div className="flex flex-col gap-md">
                <div
                  className="glass-card"
                  style={{
                    padding: 'var(--space-lg)',
                    textAlign: 'center',
                    background: 'linear-gradient(135deg, rgba(52, 211, 153, 0.05) 0%, var(--bg-secondary) 100%)',
                    border: '1px solid rgba(52, 211, 153, 0.12)',
                    animation: 'fadeIn 0.4s ease'
                  }}
                >
                  <h4 style={{ margin: 0, color: 'var(--text-secondary)' }}>{t('expenses.totalSpent')}</h4>
                  <h1 style={{ color: 'var(--accent-success)', fontSize: '3rem', margin: '15px 0 5px 0', fontFamily: 'monospace' }}>
                    {formatCurrency(expensesData.totalSpent)}
                  </h1>
                  <span style={{ fontSize: '0.85rem', color: 'var(--text-secondary)' }}>
                    {t('expenses.boughtItems', { count: expensesData.items?.length || 0 })}
                  </span>
                </div>
              </div>

              <div className="glass-card" style={{ padding: 'var(--space-lg)', animation: 'fadeIn 0.4s ease' }}>
                <h3 style={{ marginBottom: 'var(--space-md)' }}>{t('expenses.expensesByCategory')}</h3>

                {Object.keys(expensesByTag).length > 0 ? (
                  <div className="flex flex-col gap-md" style={{ marginBottom: 'var(--space-lg)' }}>
                    {Object.entries(expensesByTag).map(([tag, total]) => {
                      const percentage = expensesData.totalSpent > 0 ? (total / expensesData.totalSpent) * 100 : 0;
                      return (
                        <div key={tag}>
                          <div className="flex justify-between" style={{ fontSize: '0.9rem', marginBottom: 4 }}>
                            <span style={{ textTransform: 'capitalize', fontWeight: '600' }}>#{tag}</span>
                            <span style={{ fontWeight: 'bold' }}>{formatCurrency(total)} ({percentage.toFixed(0)}%)</span>
                          </div>
                          <div style={{ height: 8, background: 'var(--bg-secondary)', borderRadius: 4, overflow: 'hidden' }}>
                            <div style={{ height: '100%', background: 'var(--accent-success)', width: `${percentage}%`, borderRadius: 4 }} />
                          </div>
                        </div>
                      );
                    })}
                  </div>
                ) : (
                  <p style={{ fontSize: '0.9rem', color: 'var(--text-secondary)', fontStyle: 'italic', marginBottom: 'var(--space-lg)' }}>
                    {t('expenses.noExpensesByTag')}
                  </p>
                )}

                <h3 style={{ marginBottom: 'var(--space-sm)' }}>{t('expenses.purchaseHistory')}</h3>
                {expensesData.items?.length > 0 ? (
                  <div style={{ maxHeight: 300, overflowY: 'auto', paddingRight: 6 }}>
                    {expensesData.items.map(item => (
                      <div
                        key={item.id}
                        className="flex justify-between items-center"
                        style={{
                          padding: '12px 16px',
                          background: 'rgba(255, 255, 255, 0.02)',
                          borderRadius: 'var(--border-radius-md)',
                          marginBottom: '8px',
                          border: '1px solid rgba(255, 255, 255, 0.04)',
                          fontSize: '0.9rem',
                          transition: 'background 0.2s ease'
                        }}
                      >
                        <div>
                          <strong style={{ textTransform: 'capitalize' }}>{item.name}</strong>
                          <span style={{ color: 'var(--text-secondary)', marginLeft: 6 }}>({item.quantity} {item.unit})</span>
                          <div style={{ fontSize: '0.75rem', color: 'var(--text-secondary)', marginTop: 2 }}>
                            {t('expenses.paidAt')} {item.checkedAt ? new Date(item.checkedAt).toLocaleDateString() : ''}
                          </div>
                        </div>
                        <span style={{ color: 'var(--accent-success)', fontWeight: '700' }}>
                          {formatCurrency((item.price || 0) * (item.quantity || 1))}
                        </span>
                      </div>
                    ))}
                  </div>
                ) : (
                  <span style={{ fontSize: '0.9rem', color: 'var(--text-secondary)', fontStyle: 'italic' }}>
                    {t('expenses.noPurchases')}
                  </span>
                )}
              </div>
            </div>
          )}
        </div>
      )}
    </div>
  );
}
