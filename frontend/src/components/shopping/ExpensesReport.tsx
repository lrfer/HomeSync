import { useState, useEffect, useCallback } from 'react';
import { shoppingApi } from '../../services/api';
import { ExpensesResponse } from '../../types';
import { Button, FormField } from '../ui';
import { useTranslation } from 'react-i18next';
import { formatCurrency } from '../../i18n/format';
import { startOfMonthString, toLocalDateString } from '../../utils/localDate';

interface ExpensesReportProps {
  profileId: string | null;
}

export function ExpensesReport({ profileId }: ExpensesReportProps) {
  const { t } = useTranslation(['shopping', 'common']);
  const [fromDate, setFromDate] = useState(() => startOfMonthString());
  const [toDate, setToDate] = useState(() => toLocalDateString());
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
    <div className="stack stack--lg">
      <Button variant="secondary" onClick={() => setShowReport(!showReport)} className="w-full">
        {showReport ? t('expenses.hideReport') : t('expenses.showReport')}
      </Button>

      {showReport && (
        <div className="stack stack--lg u-animation-fadein-0-4s-ease">
          <div className="glass-card p-md">
            <h3 className="mb-md">{t('expenses.filterPeriod')}</h3>
            <div className="form-row form-row--2">
              <FormField label={t('expenses.startDate')}>
                <input type="date" value={fromDate} onChange={(e) => setFromDate(e.target.value)} />
              </FormField>
              <FormField label={t('expenses.endDate')}>
                <input type="date" value={toDate} onChange={(e) => setToDate(e.target.value)} />
              </FormField>
            </div>
          </div>

          {loadingExpenses ? (
            <div className="skeleton w-full u-height-200" />
          ) : (
            <div className="expenses-grid">
              <div className="stack stack--md">
                <div className="glass-card p-lg text-center bg-gradient-success-subtle">
                  <h4 className="m-0 text-secondary text-xs" style={{ textTransform: 'uppercase', letterSpacing: '0.5px' }}>{t('expenses.totalSpent')}</h4>
                  <h1 className="text-success text-2xl text-mono mt-sm mb-xs" style={{ fontWeight: 700 }}>
                    {formatCurrency(expensesData.totalSpent)}
                  </h1>
                  <span className="text-sm text-secondary">
                    {t('expenses.boughtItems', { count: purchasedLines.length })}
                  </span>
                  {expensesData.unplannedSpent > 0 && (
                    <div className="text-sm text-secondary mt-sm">
                      {t('expenses.unplannedSpent', { value: formatCurrency(expensesData.unplannedSpent) })}
                    </div>
                  )}
                </div>
              </div>

              <div className="glass-card p-lg">
                <h3 className="mb-md">{t('expenses.expensesByCategory')}</h3>

                {Object.keys(expensesByScope).length > 0 ? (
                  <div className="stack stack--md mb-lg">
                    {Object.entries(expensesByScope).map(([tag, total]) => {
                      const percentage = expensesData.totalSpent > 0 ? (total / expensesData.totalSpent) * 100 : 0;
                      return (
                        <div key={tag}>
                          <div className="row row--between text-base mb-xs">
                            <span className="font-semibold text-capitalize text-truncate">#{tag}</span>
                            <span className="font-bold shrink-0">{formatCurrency(total)} ({percentage.toFixed(0)}%)</span>
                          </div>
                          <div className="progress">
                            <div className="progress-bar progress-bar--success" style={{ width: `${percentage}%` }} />
                          </div>
                        </div>
                      );
                    })}
                  </div>
                ) : (
                  <p className="text-base text-secondary mb-lg italic">
                    {t('expenses.noExpensesByTag')}
                  </p>
                )}

                <h3 className="mb-sm">{t('expenses.purchaseHistory')}</h3>
                {purchasedLines.length > 0 ? (
                  <div className="scroll-y max-h-300 stack">
                    {purchasedLines.map(({ record, item, key }) => (
                      <div key={key} className="list-row list-row--card">
                        <div className="list-row-main">
                          <div className="list-row-title">
                            <span className="text-capitalize">{item.name}</span>
                            <span className="text-secondary font-medium text-sm">({item.quantity} {item.unit})</span>
                          </div>
                          <div className="list-row-meta">
                            {t('expenses.paidAt')} {new Date(record.purchasedAt).toLocaleDateString()}
                            {!item.wasPlanned && ` · ${t('expenses.outOfList')}`}
                          </div>
                        </div>
                        <span className="text-success font-bold text-sm shrink-0">
                          {formatCurrency((item.price || 0) * (item.quantity || 1))}
                        </span>
                      </div>
                    ))}
                  </div>
                ) : (
                  <span className="text-base text-secondary italic">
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
