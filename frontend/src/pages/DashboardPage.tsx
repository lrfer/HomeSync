import { useState, useMemo, lazy, Suspense } from 'react';
import { useNavigate } from 'react-router-dom';
import { Button, PageHeader } from '../components/ui';
import { useTranslation } from 'react-i18next';
import { formatCurrency } from '../i18n/format';
import { useDashboardData } from '../hooks/useDashboardData';

const MonthlyExpensesChart = lazy(() => import('../components/dashboard/MonthlyExpensesChart'));

// Paleta das categorias — antes duplicada em dois pontos do JSX (R22-P2).
const CATEGORY_COLORS = ['#8b5cf6', '#06b6d4', '#ec4899', '#34d399', '#60a5fa'];

interface DashboardPageProps {
  profileId: string | null;
}

export default function DashboardPage({ profileId }: DashboardPageProps) {
  const navigate = useNavigate();
  const { t, i18n } = useTranslation(['dashboard']);
  const [activeTagIndex, setActiveTagIndex] = useState<number | null>(null);

  const { loading, totalSpent, recentExpenses, pantryItems, expiringItems, shoppingList, monthlyExpenses } =
    useDashboardData(profileId);

  const pantryTotalValue = useMemo(
    () => pantryItems.reduce((acc, curr) => acc + (curr.price || 0), 0),
    [pantryItems]
  );
  const wastedValue = useMemo(
    () => expiringItems.reduce((acc, curr) => acc + (curr.price || 0), 0),
    [expiringItems]
  );
  const estimatedNextPurchase = useMemo(
    () => shoppingList
      .filter(item => !item.isChecked)
      .reduce((acc, curr) => acc + (curr.price || 0) * (curr.quantity || 1), 0),
    [shoppingList]
  );

  const tagPercentages = useMemo(() => {
    const expensesByTag: Record<string, number> = {};
    recentExpenses.forEach(record => {
      const tag = record.scopeName || t('others');
      expensesByTag[tag] = (expensesByTag[tag] || 0) + (record.totalSpent || 0);
    });
    const totalTagSpent = Object.values(expensesByTag).reduce((a, b) => a + b, 0) || 1;
    return Object.entries(expensesByTag).map(([tag, val]) => ({
      name: tag,
      value: val,
      percent: (val / totalTagSpent) * 100,
    })).sort((a, b) => b.value - a.value);
  }, [recentExpenses, t]);

  if (loading) {
    return (
      <div>
        <PageHeader title={t('loading')} />
        <div className="skeleton w-full mb-md" style={{ height: 120 }} />
        <div className="skeleton w-full" style={{ height: 350 }} />
      </div>
    );
  }

  const stats = [
    { icon: '💸', label: t('metrics.spent'), value: formatCurrency(totalSpent), cls: 'text-accent' },
    { icon: '🧊', label: t('metrics.pantryValue'), value: formatCurrency(pantryTotalValue), cls: 'text-success' },
    { icon: '⚠️', label: t('metrics.wastedRisk'), value: formatCurrency(wastedValue), cls: 'text-warning' },
    { icon: '🛒', label: t('metrics.nextPurchase'), value: formatCurrency(estimatedNextPurchase), cls: 'text-info' },
  ];

  const pendingShopping = shoppingList.filter(x => !x.isChecked);
  const dateLocale = i18n.language === 'en' ? 'en-US' : 'pt-BR';

  return (
    <div className="stack stack--lg">
      <PageHeader title={t('title')} subtitle={t('subtitle')} className="m-0" />

      {/* Grid de Cards de Métricas */}
      <div className="grid grid-4 u-gap-md" style={{ gridTemplateColumns: 'repeat(auto-fit, minmax(150px, 1fr))' }}>
        {stats.map(stat => (
          <div key={stat.label} className="glass-card p-md stat-card">
            <div className="stat-card-icon">{stat.icon}</div>
            <span className="stat-card-label">{stat.label}</span>
            <h2 className={`stat-card-value ${stat.cls}`}>{stat.value}</h2>
          </div>
        ))}
      </div>

      {/* Seção Principal de Gráficos */}
      <div className="grid grid-2 u-gap-lg">
        {/* Gráfico de Barras - Histórico Mensal */}
        <div className="glass-card p-lg stack" style={{ minHeight: 320 }}>
          <h3 className="mb-sm">{t('charts.monthlyTitle')}</h3>
          {monthlyExpenses.length > 0 ? (
            <div className="grow" style={{ minHeight: 220 }}>
              <Suspense fallback={<div className="skeleton w-full" style={{ height: 220 }} />}>
                <MonthlyExpensesChart data={monthlyExpenses} formatCurrency={formatCurrency} tooltipLabel={t('charts.tooltipSpent')} />
              </Suspense>
            </div>
          ) : (
            <div className="empty-state grow">
              <div className="empty-state-icon">📊</div>
              <p>{t('charts.noMonthlyData')}</p>
            </div>
          )}
        </div>

        {/* Gráfico de Rosca - Divisão por Categoria */}
        <div className="glass-card p-lg stack" style={{ minHeight: 320 }}>
          <h3 className="mb-sm">{t('charts.categoryTitle')}</h3>

          {tagPercentages.length > 0 ? (
            <div className="row row--wrap grow" style={{ gap: 'var(--space-lg)' }}>
              <div className="shrink-0" style={{ position: 'relative', width: 130, height: 130 }}>
                <svg viewBox="0 0 42 42" width="100%" height="100%">
                  <circle cx="21" cy="21" r="15.915" fill="transparent" stroke="var(--border-color)" strokeWidth="4" />
                  {(() => {
                    let accumulatedPercent = 0;
                    return tagPercentages.map((item, idx) => {
                      const color = CATEGORY_COLORS[idx % CATEGORY_COLORS.length];
                      const strokeDasharray = `${item.percent} ${100 - item.percent}`;
                      const strokeDashoffset = 100 - accumulatedPercent + 25;
                      accumulatedPercent += item.percent;
                      return (
                        <circle
                          key={idx}
                          cx="21" cy="21" r="15.915"
                          fill="transparent"
                          stroke={color}
                          strokeWidth={activeTagIndex === idx ? '5.5' : '4'}
                          strokeDasharray={strokeDasharray}
                          strokeDashoffset={strokeDashoffset}
                          style={{ cursor: 'pointer', transition: 'stroke-width 0.2s ease' }}
                          onMouseEnter={() => setActiveTagIndex(idx)}
                          onMouseLeave={() => setActiveTagIndex(null)}
                          onTouchStart={() => setActiveTagIndex(idx)}
                        />
                      );
                    });
                  })()}
                </svg>
                <div className="stack text-center" style={{ position: 'absolute', inset: 0, alignItems: 'center', justifyContent: 'center', gap: 0, pointerEvents: 'none' }}>
                  {activeTagIndex !== null && tagPercentages[activeTagIndex] ? (
                    <>
                      <span className="text-xs text-accent font-bold text-capitalize">{tagPercentages[activeTagIndex].name}</span>
                      <span className="text-sm font-bold">{Math.round(tagPercentages[activeTagIndex].percent)}%</span>
                    </>
                  ) : (
                    <>
                      <span className="stat-card-label">{t('charts.tags')}</span>
                      <span className="text-base font-bold">{tagPercentages.length}</span>
                    </>
                  )}
                </div>
              </div>

              <div className="stack stack--xs grow" style={{ minWidth: 150 }}>
                {tagPercentages.slice(0, 4).map((item, idx) => {
                  const color = CATEGORY_COLORS[idx % CATEGORY_COLORS.length];
                  return (
                    <div
                      key={idx}
                      className="row row--between text-sm p-sm"
                      style={{ cursor: 'pointer', borderRadius: 6, background: activeTagIndex === idx ? 'var(--bg-soft-hover)' : 'transparent', transition: 'background 0.2s ease' }}
                      onMouseEnter={() => setActiveTagIndex(idx)}
                      onMouseLeave={() => setActiveTagIndex(null)}
                    >
                      <span className="row grow">
                        <span className="shrink-0" style={{ width: 10, height: 10, borderRadius: '50%', background: color, display: 'inline-block' }} />
                        <span className="text-capitalize text-truncate">{item.name}</span>
                      </span>
                      <strong className="shrink-0">{formatCurrency(item.value)} ({Math.round(item.percent)}%)</strong>
                    </div>
                  );
                })}
              </div>
            </div>
          ) : (
            <div className="empty-state grow">
              <div className="empty-state-icon">🛒</div>
              <p>{t('charts.noCategoryData')}</p>
            </div>
          )}
        </div>
      </div>

      {/* Alertas Rápidos e Itens Críticos */}
      <div className="grid grid-2 u-gap-lg">
        <div className="glass-card p-md">
          <h3>{t('alerts.urgentTitle')}</h3>
          {expiringItems.length > 0 ? (
            <div className="mt-sm">
              {expiringItems.slice(0, 4).map(item => (
                <div key={item.id} className="list-row">
                  <div className="list-row-main">
                    <h4 className="list-row-title">{item.name}</h4>
                    <span className="list-row-meta">
                      {t('alerts.qty')} {item.quantity} {item.unit} | {t('alerts.price')} {formatCurrency(item.price || 0)}
                    </span>
                  </div>
                  <span className="tag tag-danger">
                    {t('alerts.expires')} {item.expirationDate ? new Date(item.expirationDate).toLocaleDateString(dateLocale) : ''}
                  </span>
                </div>
              ))}
              <Button variant="secondary" size="sm" className="w-full mt-md" onClick={() => navigate('/pantry')}>
                {t('alerts.goToPantry')}
              </Button>
            </div>
          ) : (
            <div className="empty-state">
              <div className="empty-state-icon">✅</div>
              <p>{t('alerts.allGood')}</p>
            </div>
          )}
        </div>

        <div className="glass-card p-md">
          <h3>{t('alerts.shoppingTitle')}</h3>
          {pendingShopping.length > 0 ? (
            <div className="mt-sm">
              {pendingShopping.slice(0, 4).map(item => (
                <div key={item.id} className="list-row">
                  <div className="list-row-main">
                    <h4 className="list-row-title">{item.name}</h4>
                    <span className="list-row-meta">
                      {t('alerts.qtyNeeded')} {item.quantity} {item.unit}
                    </span>
                  </div>
                  <strong className="text-base text-info shrink-0">
                    {item.price && item.price > 0 ? formatCurrency((item.price * item.quantity)) : t('alerts.noPrice')}
                  </strong>
                </div>
              ))}
              <Button variant="secondary" size="sm" className="w-full mt-md" onClick={() => navigate('/shoppinglist')}>
                {t('alerts.goToShopping')}
              </Button>
            </div>
          ) : (
            <div className="empty-state">
              <div className="empty-state-icon">🛒</div>
              <p>{t('alerts.shoppingEmpty')}</p>
            </div>
          )}
        </div>
      </div>
    </div>
  );
}
