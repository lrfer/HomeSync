import { useState, useEffect, useCallback } from 'react';
import { shoppingApi } from '../../services/api';
import { ExpensesResponse } from '../../types';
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
  const [expensesData, setExpensesData] = useState<ExpensesResponse>({ totalSpent: 0, unplannedSpent: 0, records: [] });
  const [loadingExpenses, setLoadingExpenses] = useState(false);

  const loadExpensesReport = useCallback(async () => {
    setLoadingExpenses(true);
    try {
      const data = await shoppingApi.getExpenses(fromDate, toDate);
      setExpensesData(data || { totalSpent: 0, unplannedSpent: 0, records: [] });
    } catch (err: unknown) {
      console.error(t('expenses.loadError'), err);
    }
    setLoadingExpenses(false);
  }, [fromDate, toDate, t]);

  useEffect(() => {
    loadExpensesReport();
  }, [loadExpensesReport, profileId]);

  // Agora por ESCOPO da compra (a tag principal é a lista), não pela primeira tag solta do item.
  const expensesByScope: Record<string, number> = {};
  expensesData.records?.forEach(record => {
    const scope = record.scopeName || 'Geral';
    expensesByScope[scope] = (expensesByScope[scope] || 0) + record.totalSpent;
  });

  // Linhas do histórico: achatamos os itens de todas as compras do período.
  const purchasedLines = (expensesData.records ?? []).flatMap(record =>
    record.items.map((item, idx) => ({ record, item, key: `${record.id}-${idx}` })),
  );

  const [showReport, setShowReport] = useState(false);

  return (
    <div className="flex flex-col gap-lg">
      <Button
        variant="secondary"
        onClick={() => setShowReport(!showReport)}
        className="u-w-full"
      >
        {showReport ? t('expenses.hideReport') : t('expenses.showReport')}
      </Button>

      {showReport && (
        <div className="u-flex u-gap-lg u-flex-direction-column u-animation-fadein-0-4s-ease">
          <div className="glass-card u-p-md">
            <h3 className="u-mb-md">{t('expenses.filterPeriod')}</h3>
            <div className="grid grid-2 u-gap-md u-align-items-end">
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
            <div className="skeleton u-w-full u-height-200" />
          ) : (
            <div className="expenses-grid">
              <div className="flex flex-col gap-md">
                <div
                  className="glass-card u-p-lg u-text-center bg-gradient-success-subtle u-border-1px-solid-rgba-52-211-153-0-12 u-animation-fadein-0-4s-ease"
                >
                  <h4 className="u-m-0 u-text-secondary">{t('expenses.totalSpent')}</h4>
                  <h1 className="u-text-success u-text-3xl u-margin-15px-0-5px-0 u-font-family-monospace">
                    {formatCurrency(expensesData.totalSpent)}
                  </h1>
                  <span className="u-text-sm u-text-secondary">
                    {t('expenses.boughtItems', { count: purchasedLines.length })}
                  </span>
                  {expensesData.unplannedSpent > 0 && (
                    <div className="u-text-sm u-text-secondary u-margin-top-8">
                      {t('expenses.unplannedSpent', { value: formatCurrency(expensesData.unplannedSpent) })}
                    </div>
                  )}
                </div>
              </div>

              <div className="glass-card u-p-lg u-animation-fadein-0-4s-ease">
                <h3 className="u-mb-md">{t('expenses.expensesByCategory')}</h3>

                {Object.keys(expensesByScope).length > 0 ? (
                  <div className="flex flex-col gap-md u-mb-lg">
                    {Object.entries(expensesByScope).map(([tag, total]) => {
                      const percentage = expensesData.totalSpent > 0 ? (total / expensesData.totalSpent) * 100 : 0;
                      return (
                        <div key={tag}>
                          <div className="flex justify-between u-text-base u-mb-1">
                            <span className="u-font-semibold u-text-transform-capitalize">#{tag}</span>
                            <span className="u-font-bold">{formatCurrency(total)} ({percentage.toFixed(0)}%)</span>
                          </div>
                          <div className="u-height-8 u-background-bg-secondary u-border-radius-4 u-overflow-hidden">
                            <div style={{ height: '100%', background: 'var(--accent-success)', width: `${percentage}%`, borderRadius: 4 }} />
                          </div>
                        </div>
                      );
                    })}
                  </div>
                ) : (
                  <p className="u-text-base u-text-secondary u-mb-lg u-font-style-italic">
                    {t('expenses.noExpensesByTag')}
                  </p>
                )}

                <h3 className="u-mb-sm">{t('expenses.purchaseHistory')}</h3>
                {purchasedLines.length > 0 ? (
                  <div className="u-max-height-300 u-overflow-y-auto u-padding-right-6">
                    {purchasedLines.map(({ record, item, key }) => (
                      <div
                        key={key}
                        className="flex justify-between items-center u-text-base u-padding-12px-16px u-background-rgba-255-255-255-0-02 u-border-radius-border-radius-md u-margin-bottom-8px u-border-1px-solid-rgba-255-255-255-0-04 u-transition-background-0-2s-ease"
                      >
                        <div>
                          <strong className="u-text-transform-capitalize">{item.name}</strong>
                          <span className="u-text-secondary u-margin-left-6">({item.quantity} {item.unit})</span>
                          <div className="u-text-xs u-text-secondary u-margin-top-2">
                            {t('expenses.paidAt')} {new Date(record.purchasedAt).toLocaleDateString()}
                            {!item.wasPlanned && ` · ${t('expenses.outOfList')}`}
                          </div>
                        </div>
                        <span className="u-text-success u-font-weight-700">
                          {formatCurrency((item.price || 0) * (item.quantity || 1))}
                        </span>
                      </div>
                    ))}
                  </div>
                ) : (
                  <span className="u-text-base u-text-secondary u-font-style-italic">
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
