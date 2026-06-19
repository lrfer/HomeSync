import { useState, lazy, Suspense } from 'react';
import { useNavigate } from 'react-router-dom';
import { Button } from '../components/ui';
import { useTranslation } from 'react-i18next';
import { formatCurrency } from '../i18n/format';
import { useDashboardData } from '../hooks/useDashboardData';

const MonthlyExpensesChart = lazy(() => import('../components/dashboard/MonthlyExpensesChart'));

interface DashboardPageProps {
  profileId: string | null;
}

export default function DashboardPage({ profileId }: DashboardPageProps) {
  const navigate = useNavigate();
  const { t, i18n } = useTranslation(['dashboard']);
  const [activeTagIndex, setActiveTagIndex] = useState<number | null>(null);

  const { loading, totalSpent, recentExpenses, pantryItems, expiringItems, shoppingList, monthlyExpenses } =
    useDashboardData(profileId);

  const pantryTotalValue = pantryItems.reduce((acc, curr) => acc + (curr.price || 0), 0);
  const wastedValue = expiringItems.reduce((acc, curr) => acc + (curr.price || 0), 0);
  const estimatedNextPurchase = shoppingList
    .filter(item => !item.isChecked)
    .reduce((acc, curr) => acc + (curr.price || 0) * (curr.quantity || 1), 0);

  const expensesByTag: Record<string, number> = {};
  recentExpenses.forEach(item => {
    const tags = item.tags && item.tags.length > 0 ? item.tags : [t('others')];
    tags.forEach(tag => {
      expensesByTag[tag] = (expensesByTag[tag] || 0) + (item.price || 0);
    });
  });

  const totalTagSpent = Object.values(expensesByTag).reduce((a, b) => a + b, 0) || 1;
  const tagPercentages = Object.entries(expensesByTag).map(([tag, val]) => ({
    name: tag,
    value: val,
    percent: (val / totalTagSpent) * 100,
  })).sort((a, b) => b.value - a.value);

  if (loading) {
    return (
      <div className="u-p-lg">
        <h1 className="section-title">{t('loading')}</h1>
        <div className="skeleton u-w-full u-mb-md" style={{ height: 120 }} />
        <div className="skeleton u-w-full" style={{ height: 350 }} />
      </div>
    );
  }

  return (
    <div className="u-flex u-gap-lg" style={{ flexDirection: 'column' }}>
      <div>
        <h1 className="section-title u-m-0">
          <span className="text-gradient">{t('title')}</span>
        </h1>
        <p className="section-subtitle" style={{ margin: '4px 0 0 0' }}>{t('subtitle')}</p>
      </div>

      {/* Grid de Cards de Métricas */}
      <div className="grid grid-4 u-gap-md">
        <div className="glass-card u-p-md">
          <div style={{ fontSize: '1.8rem', marginBottom: '8px' }}>💸</div>
          <span className="u-text-sm u-text-secondary" style={{ textTransform: 'uppercase' }}>{t('metrics.spent')}</span>
          <h2 className="u-text-accent" style={{ marginTop: '4px' }}>{formatCurrency(totalSpent)}</h2>
        </div>

        <div className="glass-card u-p-md">
          <div style={{ fontSize: '1.8rem', marginBottom: '8px' }}>🧊</div>
          <span className="u-text-sm u-text-secondary" style={{ textTransform: 'uppercase' }}>{t('metrics.pantryValue')}</span>
          <h2 style={{ color: 'var(--success)', marginTop: '4px' }}>{formatCurrency(pantryTotalValue)}</h2>
        </div>

        <div className="glass-card u-p-md">
          <div style={{ fontSize: '1.8rem', marginBottom: '8px' }}>⚠️</div>
          <span className="u-text-sm u-text-secondary" style={{ textTransform: 'uppercase' }}>{t('metrics.wastedRisk')}</span>
          <h2 className="u-text-warning" style={{ marginTop: '4px' }}>{formatCurrency(wastedValue)}</h2>
        </div>

        <div className="glass-card u-p-md">
          <div style={{ fontSize: '1.8rem', marginBottom: '8px' }}>🛒</div>
          <span className="u-text-sm u-text-secondary" style={{ textTransform: 'uppercase' }}>{t('metrics.nextPurchase')}</span>
          <h2 style={{ color: 'var(--info)', marginTop: '4px' }}>{formatCurrency(estimatedNextPurchase)}</h2>
        </div>
      </div>

      {/* Seção Principal de Gráficos */}
      <div className="grid grid-2 u-gap-lg">
        {/* Gráfico de Barras - Histórico Mensal */}
        <div className="glass-card u-p-lg u-flex" style={{ minHeight: '320px', flexDirection: 'column' }}>
          <h3 className="u-mb-lg">{t('charts.monthlyTitle')}</h3>
          {monthlyExpenses.length > 0 ? (
            <div className="u-flex-1" style={{ minHeight: '220px' }}>
              <Suspense fallback={<div className="skeleton u-h-full u-w-full" style={{ borderRadius: '8px' }} />}>
                <MonthlyExpensesChart data={monthlyExpenses} formatCurrency={formatCurrency} tooltipLabel={t('charts.tooltipSpent')} />
              </Suspense>
            </div>
          ) : (
            <div className="empty-state u-flex-1 u-flex u-items-center u-justify-center" style={{ flexDirection: 'column' }}>
              <div className="empty-state-icon">📊</div>
              <p>{t('charts.noMonthlyData')}</p>
            </div>
          )}
        </div>

        {/* Gráfico de Pizza/Rosca - Divisão por Categoria */}
        <div className="glass-card u-p-lg u-flex" style={{ minHeight: '320px', flexDirection: 'column' }}>
          <h3 className="u-mb-lg">{t('charts.categoryTitle')}</h3>

          {tagPercentages.length > 0 ? (
            <div className="u-flex-1 u-flex u-items-center u-gap-lg u-flex-wrap">
              <div style={{ position: 'relative', width: '130px', height: '130px', flexShrink: 0 }}>
                <svg viewBox="0 0 42 42" width="100%" height="100%">
                  <circle cx="21" cy="21" r="15.915" fill="transparent" stroke="rgba(255,255,255,0.05)" strokeWidth="4" />
                  {(() => {
                    let accumulatedPercent = 0;
                    const colors = ['#8b5cf6', '#06b6d4', '#ec4899', '#34d399', '#60a5fa'];
                    return tagPercentages.map((item, idx) => {
                      const color = colors[idx % colors.length];
                      const strokeDasharray = `${item.percent} ${100 - item.percent}`;
                      const strokeDashoffset = 100 - accumulatedPercent + 25;
                      accumulatedPercent += item.percent;
                      return (
                        <circle
                          key={idx}
                          cx="21" cy="21" r="15.915"
                          fill="transparent"
                          stroke={color}
                          strokeWidth={activeTagIndex === idx ? "5.5" : "4"}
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
                <div className="u-flex u-items-center u-justify-center" style={{ position: 'absolute', inset: 0, flexDirection: 'column', pointerEvents: 'none' }}>
                  {activeTagIndex !== null && tagPercentages[activeTagIndex] ? (
                    <>
                      <span className="u-text-xs u-text-accent u-font-bold" style={{ textTransform: 'capitalize' }}>
                        {tagPercentages[activeTagIndex].name}
                      </span>
                      <span className="u-text-sm u-font-bold">
                        {Math.round(tagPercentages[activeTagIndex].percent)}%
                      </span>
                    </>
                  ) : (
                    <>
                      <span className="u-text-secondary" style={{ fontSize: '0.65rem', textTransform: 'uppercase' }}>{t('charts.tags')}</span>
                      <span className="u-text-base u-font-bold">{tagPercentages.length}</span>
                    </>
                  )}
                </div>
              </div>

              <div className="u-flex-1 u-flex" style={{ flexDirection: 'column', gap: '8px', minWidth: '150px' }}>
                {tagPercentages.slice(0, 4).map((item, idx) => {
                  const colors = ['#8b5cf6', '#06b6d4', '#ec4899', '#34d399', '#60a5fa'];
                  const color = colors[idx % colors.length];
                  return (
                    <div
                      key={idx}
                      className="flex justify-between items-center u-text-sm" style={{ cursor: 'pointer', padding: '4px 8px', borderRadius: '6px', background: activeTagIndex === idx ? 'rgba(255, 255, 255, 0.05)' : 'transparent', transition: 'background 0.2s ease' }}
                      onMouseEnter={() => setActiveTagIndex(idx)}
                      onMouseLeave={() => setActiveTagIndex(null)}
                    >
                      <span className="flex items-center gap-sm">
                        <span style={{ width: 10, height: 10, borderRadius: '50%', background: color, display: 'inline-block' }} />
                        <span style={{ textTransform: 'capitalize' }}>{item.name}</span>
                      </span>
                      <strong className="u-text-primary">{formatCurrency(item.value)} ({Math.round(item.percent)}%)</strong>
                    </div>
                  );
                })}
              </div>
            </div>
          ) : (
            <div className="empty-state u-flex-1" style={{ padding: 0 }}>
              <div className="empty-state-icon">🛒</div>
              <p>{t('charts.noCategoryData')}</p>
            </div>
          )}
        </div>
      </div>

      {/* Alertas Rápidos e Itens Críticos */}
      <div className="grid grid-2 u-gap-lg">
        <div className="glass-card u-p-md">
          <h3>{t('alerts.urgentTitle')}</h3>
          {expiringItems.length > 0 ? (
            <div className="u-mt-md">
              {expiringItems.slice(0, 4).map(item => (
                <div key={item.id} className="flex justify-between items-center" style={{ padding: '8px 0', borderBottom: '1px solid var(--border-color)' }}>
                  <div>
                    <h4 className="u-m-0">{item.name}</h4>
                    <span className="u-text-sm u-text-secondary">
                      {t('alerts.qty')} {item.quantity} {item.unit} | {t('alerts.price')} {formatCurrency(item.price || 0)}
                    </span>
                  </div>
                  <span className="u-text-sm u-font-bold" style={{ padding: '2px 8px', borderRadius: 'var(--border-radius-full)', background: 'rgba(239, 68, 68, 0.15)', color: 'var(--danger)' }}>
                    {t('alerts.expires')} {item.expirationDate ? new Date(item.expirationDate).toLocaleDateString(i18n.language === 'en' ? 'en-US' : 'pt-BR') : ''}
                  </span>
                </div>
              ))}
              <Button variant="secondary" size="sm" className="u-w-full u-mt-md" onClick={() => navigate('/pantry')}>
                {t('alerts.goToPantry')}
              </Button>
            </div>
          ) : (
            <div className="empty-state" style={{ padding: 'var(--space-lg) 0' }}>
              <div className="empty-state-icon">✅</div>
              <p>{t('alerts.allGood')}</p>
            </div>
          )}
        </div>

        <div className="glass-card u-p-md">
          <h3>{t('alerts.shoppingTitle')}</h3>
          {shoppingList.filter(x => !x.isChecked).length > 0 ? (
            <div className="u-mt-md">
              {shoppingList.filter(x => !x.isChecked).slice(0, 4).map(item => (
                <div key={item.id} className="flex justify-between items-center" style={{ padding: '8px 0', borderBottom: '1px solid var(--border-color)' }}>
                  <div>
                    <h4 className="u-m-0">{item.name}</h4>
                    <span className="u-text-sm u-text-secondary">
                      {t('alerts.qtyNeeded')} {item.quantity} {item.unit}
                    </span>
                  </div>
                  <strong className="u-text-base" style={{ color: 'var(--info)' }}>
                    {item.price && item.price > 0 ? formatCurrency((item.price * item.quantity)) : t('alerts.noPrice')}
                  </strong>
                </div>
              ))}
              <Button variant="secondary" size="sm" className="u-w-full u-mt-md" onClick={() => navigate('/shoppinglist')}>
                {t('alerts.goToShopping')}
              </Button>
            </div>
          ) : (
            <div className="empty-state" style={{ padding: 'var(--space-lg) 0' }}>
              <div className="empty-state-icon">🛒</div>
              <p>{t('alerts.shoppingEmpty')}</p>
            </div>
          )}
        </div>
      </div>
    </div>
  );
}
