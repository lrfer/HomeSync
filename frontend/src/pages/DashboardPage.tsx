import { useState, useEffect } from 'react';
import { useNavigate } from 'react-router-dom';
import { BarChart, Bar, XAxis, YAxis, CartesianGrid, Tooltip, ResponsiveContainer } from 'recharts';
import { shoppingApi, pantryApi } from '../services/api';
import { PantryItem, ShoppingItem } from '../types';
import { Button } from '../components/ui';
import { useTranslation } from 'react-i18next';
import { formatCurrency } from '../i18n/format';

interface DashboardPageProps {
  profileId: string | null;
}

export default function DashboardPage({ profileId }: DashboardPageProps) {
  const navigate = useNavigate();
  const [loading, setLoading] = useState(true);
  const [totalSpent, setTotalSpent] = useState(0);
  const [recentExpenses, setRecentExpenses] = useState<ShoppingItem[]>([]);
  const [pantryItems, setPantryItems] = useState<PantryItem[]>([]);
  const [expiringItems, setExpiringItems] = useState<PantryItem[]>([]);
  const [shoppingList, setShoppingList] = useState<ShoppingItem[]>([]);
  const [activeTagIndex, setActiveTagIndex] = useState<number | null>(null);
  const [monthlyExpenses, setMonthlyExpenses] = useState<{ label: string; totalSpent: number; itemCount: number }[]>([]);
  const { t, i18n } = useTranslation(['dashboard']);

  useEffect(() => {
    loadDashboardData();
  }, [profileId]);

  async function loadDashboardData() {
    setLoading(true);
    try {
      const today = new Date().toISOString().split('T')[0];
      const thirtyDaysAgo = new Date(Date.now() - 30 * 24 * 60 * 60 * 1000).toISOString().split('T')[0];

      // 1. Carrega despesas dos últimos 30 dias
      const expenseData = await shoppingApi.getExpenses(thirtyDaysAgo, today);
      setTotalSpent(expenseData?.totalSpent || 0);
      setRecentExpenses(expenseData?.items || []);

      // 2. Carrega itens da dispensa
      const pantryData = await pantryApi.getAll();
      setPantryItems(pantryData || []);

      // 3. Carrega itens prestes a expirar
      const expiring = await pantryApi.getExpiring(7);
      setExpiringItems(expiring || []);

      // 4. Carrega lista de compras
      const shopData = await shoppingApi.getAll();
      setShoppingList(shopData || []);

      // 5. Carrega gastos mensais (6 meses) para gráfico de barras
      const monthly = await shoppingApi.getMonthlyExpenses(6);
      setMonthlyExpenses(monthly || []);

    } catch (err) {
      console.error('Erro ao carregar dados do dashboard, usando cache local:', err);
      try {
        const [cachedPantry, cachedShopping] = await Promise.all([
          pantryApi.getAll(),
          shoppingApi.getAll(),
        ]);
        setPantryItems(cachedPantry || []);
        setShoppingList(cachedShopping || []);
        const expiring = (cachedPantry || []).filter((item: PantryItem) =>
          item.expirationDate &&
          new Date(item.expirationDate).getTime() - Date.now() < 7 * 24 * 60 * 60 * 1000
        );
        setExpiringItems(expiring);
      } catch (cacheErr) {
        console.error('Falha também no cache local:', cacheErr);
      }
    }
    setLoading(false);
  }

  // Cálculos de Estatísticas
  const pantryTotalValue = pantryItems.reduce((acc, curr) => acc + (curr.price || 0), 0);
  const wastedValue = expiringItems.reduce((acc, curr) => acc + (curr.price || 0), 0);
  
  // Próxima compra estimada
  const estimatedNextPurchase = shoppingList
    .filter(item => !item.isChecked)
    .reduce((acc, curr) => acc + (curr.price || 0) * (curr.quantity || 1), 0);

  // Agrupar gastos recentes por tags para o gráfico de Rosca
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
    percent: (val / totalTagSpent) * 100
  })).sort((a, b) => b.value - a.value);

  if (loading) {
    return (
      <div style={{ padding: 'var(--space-lg)' }}>
        <h1 className="section-title">{t('loading')}</h1>
        <div className="skeleton" style={{ height: 120, width: '100%', marginBottom: 'var(--space-md)' }} />
        <div className="skeleton" style={{ height: 350, width: '100%' }} />
      </div>
    );
  }

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: 'var(--space-lg)' }}>
      <div>
        <h1 className="section-title" style={{ margin: 0 }}>
          <span className="text-gradient">{t('title')}</span>
        </h1>
        <p className="section-subtitle" style={{ margin: '4px 0 0 0' }}>{t('subtitle')}</p>
      </div>

      {/* Grid de Cards de Métricas */}
      <div className="grid grid-4" style={{ gap: 'var(--space-md)' }}>
        <div className="glass-card" style={{ padding: 'var(--space-md)' }}>
          <div style={{ fontSize: '1.8rem', marginBottom: '8px' }}>💸</div>
          <span style={{ fontSize: '0.8rem', color: 'var(--text-secondary)', textTransform: 'uppercase' }}>{t('metrics.spent')}</span>
          <h2 style={{ color: 'var(--accent-primary)', marginTop: '4px' }}>{formatCurrency(totalSpent)}</h2>
        </div>

        <div className="glass-card" style={{ padding: 'var(--space-md)' }}>
          <div style={{ fontSize: '1.8rem', marginBottom: '8px' }}>🧊</div>
          <span style={{ fontSize: '0.8rem', color: 'var(--text-secondary)', textTransform: 'uppercase' }}>{t('metrics.pantryValue')}</span>
          <h2 style={{ color: 'var(--success)', marginTop: '4px' }}>{formatCurrency(pantryTotalValue)}</h2>
        </div>

        <div className="glass-card" style={{ padding: 'var(--space-md)' }}>
          <div style={{ fontSize: '1.8rem', marginBottom: '8px' }}>⚠️</div>
          <span style={{ fontSize: '0.8rem', color: 'var(--text-secondary)', textTransform: 'uppercase' }}>{t('metrics.wastedRisk')}</span>
          <h2 style={{ color: 'var(--warning)', marginTop: '4px' }}>{formatCurrency(wastedValue)}</h2>
        </div>

        <div className="glass-card" style={{ padding: 'var(--space-md)' }}>
          <div style={{ fontSize: '1.8rem', marginBottom: '8px' }}>🛒</div>
          <span style={{ fontSize: '0.8rem', color: 'var(--text-secondary)', textTransform: 'uppercase' }}>{t('metrics.nextPurchase')}</span>
          <h2 style={{ color: 'var(--info)', marginTop: '4px' }}>{formatCurrency(estimatedNextPurchase)}</h2>
        </div>
      </div>

      {/* Seção Principal de Gráficos */}
      <div className="grid grid-2" style={{ gap: 'var(--space-lg)' }}>
        {/* Gráfico de Barras - Histórico Mensal (recharts) */}
        <div className="glass-card" style={{ padding: 'var(--space-lg)', minHeight: '320px', display: 'flex', flexDirection: 'column' }}>
          <h3 style={{ marginBottom: 'var(--space-lg)' }}>{t('charts.monthlyTitle')}</h3>
          {monthlyExpenses.length > 0 ? (
            <div style={{ flex: 1, minHeight: '220px' }}>
              <ResponsiveContainer width="100%" height={220}>
                <BarChart data={monthlyExpenses} margin={{ top: 4, right: 8, left: 0, bottom: 0 }}>
                  <CartesianGrid strokeDasharray="3 3" stroke="rgba(255,255,255,0.08)" />
                  <XAxis dataKey="label" tick={{ fill: 'var(--text-secondary)', fontSize: 12 }} axisLine={false} tickLine={false} />
                  <YAxis tickFormatter={(v: number) => formatCurrency(v)} tick={{ fill: 'var(--text-secondary)', fontSize: 11 }} axisLine={false} tickLine={false} width={80} />
                  <Tooltip
                    formatter={(value: number) => [formatCurrency(value), t('charts.tooltipSpent')]}
                    contentStyle={{ background: 'var(--surface-2)', border: '1px solid var(--border-color)', borderRadius: '8px', color: 'var(--text-primary)' }}
                    cursor={{ fill: 'rgba(255,255,255,0.04)' }}
                  />
                  <Bar dataKey="totalSpent" fill="url(#barGradient)" radius={[4, 4, 0, 0]} />
                  <defs>
                    <linearGradient id="barGradient" x1="0" y1="0" x2="0" y2="1">
                      <stop offset="0%" stopColor="var(--accent-primary)" stopOpacity={0.9} />
                      <stop offset="100%" stopColor="var(--accent-secondary, var(--accent-primary))" stopOpacity={0.5} />
                    </linearGradient>
                  </defs>
                </BarChart>
              </ResponsiveContainer>
            </div>
          ) : (
            <div className="empty-state" style={{ flex: 1, display: 'flex', flexDirection: 'column', alignItems: 'center', justifyContent: 'center' }}>
              <div className="empty-state-icon">📊</div>
              <p>{t('charts.noMonthlyData')}</p>
            </div>
          )}
        </div>

        {/* Gráfico de Pizza/Rosca - Divisão por Categoria */}
        <div className="glass-card" style={{ padding: 'var(--space-lg)', minHeight: '320px', display: 'flex', flexDirection: 'column' }}>
          <h3 style={{ marginBottom: 'var(--space-lg)' }}>{t('charts.categoryTitle')}</h3>
          
          {tagPercentages.length > 0 ? (
            <div style={{ flex: 1, display: 'flex', alignItems: 'center', gap: 'var(--space-lg)', flexWrap: 'wrap' }}>
              {/* Gráfico de Donut SVG */}
              <div style={{ position: 'relative', width: '130px', height: '130px', flexShrink: 0 }}>
                <svg viewBox="0 0 42 42" width="100%" height="100%">
                  <circle cx="21" cy="21" r="15.915" fill="transparent" stroke="rgba(255,255,255,0.05)" strokeWidth="4" />
                  {(() => {
                    let accumulatedPercent = 0;
                    const colors = ['#8b5cf6', '#06b6d4', '#ec4899', '#34d399', '#60a5fa'];
                    return tagPercentages.map((item, idx) => {
                      const color = colors[idx % colors.length];
                      const strokeDasharray = `${item.percent} ${100 - item.percent}`;
                      const strokeDashoffset = 100 - accumulatedPercent + 25; // +25 para iniciar do topo (12 horas)
                      accumulatedPercent += item.percent;
                      return (
                        <circle
                          key={idx}
                          cx="21"
                          cy="21"
                          r="15.915"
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
                <div style={{ position: 'absolute', inset: 0, display: 'flex', alignItems: 'center', justifyContent: 'center', flexDirection: 'column', pointerEvents: 'none' }}>
                  {activeTagIndex !== null && tagPercentages[activeTagIndex] ? (
                    <>
                      <span style={{ fontSize: '0.75rem', color: 'var(--accent-primary)', fontWeight: 'bold', textTransform: 'capitalize' }}>
                        {tagPercentages[activeTagIndex].name}
                      </span>
                      <span style={{ fontSize: '0.85rem', fontWeight: 'bold' }}>
                        {Math.round(tagPercentages[activeTagIndex].percent)}%
                      </span>
                    </>
                  ) : (
                    <>
                      <span style={{ fontSize: '0.65rem', color: 'var(--text-secondary)', textTransform: 'uppercase' }}>{t('charts.tags')}</span>
                      <span style={{ fontSize: '1rem', fontWeight: 'bold' }}>{tagPercentages.length}</span>
                    </>
                  )}
                </div>
              </div>

              {/* Legenda das Tags */}
              <div style={{ flex: 1, display: 'flex', flexDirection: 'column', gap: '8px', minWidth: '150px' }}>
                {tagPercentages.slice(0, 4).map((item, idx) => {
                  const colors = ['#8b5cf6', '#06b6d4', '#ec4899', '#34d399', '#60a5fa'];
                  const color = colors[idx % colors.length];
                  return (
                    <div 
                      key={idx} 
                      className="flex justify-between items-center" 
                      style={{ 
                        fontSize: '0.85rem', 
                        cursor: 'pointer', 
                        padding: '4px 8px', 
                        borderRadius: '6px',
                        background: activeTagIndex === idx ? 'rgba(255,255,255,0.05)' : 'transparent',
                        transition: 'background 0.2s ease'
                      }}
                      onMouseEnter={() => setActiveTagIndex(idx)}
                      onMouseLeave={() => setActiveTagIndex(null)}
                    >
                      <span className="flex items-center gap-sm">
                        <span style={{ width: 10, height: 10, borderRadius: '50%', background: color, display: 'inline-block' }} />
                        <span style={{ textTransform: 'capitalize' }}>{item.name}</span>
                      </span>
                      <strong style={{ color: 'var(--text-primary)' }}>{formatCurrency(item.value)} ({Math.round(item.percent)}%)</strong>
                    </div>
                  );
                })}
              </div>
            </div>
          ) : (
            <div className="empty-state" style={{ flex: 1, padding: 0 }}>
              <div className="empty-state-icon">🛒</div>
              <p>{t('charts.noCategoryData')}</p>
            </div>
          )}
        </div>
      </div>

      {/* Alertas Rápidos e Itens Críticos */}
      <div className="grid grid-2" style={{ gap: 'var(--space-lg)' }}>
        {/* Desperdício e Próximos de Vencer */}
        <div className="glass-card" style={{ padding: 'var(--space-md)' }}>
          <h3>{t('alerts.urgentTitle')}</h3>
          {expiringItems.length > 0 ? (
            <div style={{ marginTop: 'var(--space-md)' }}>
              {expiringItems.slice(0, 4).map(item => (
                <div key={item.id} className="flex justify-between items-center" style={{ padding: '8px 0', borderBottom: '1px solid var(--border-color)' }}>
                  <div>
                    <h4 style={{ margin: 0 }}>{item.name}</h4>
                    <span style={{ fontSize: '0.8rem', color: 'var(--text-secondary)' }}>
                      {t('alerts.qty')} {item.quantity} {item.unit} | {t('alerts.price')} {formatCurrency(item.price || 0)}
                    </span>
                  </div>
                  <span style={{ fontSize: '0.8rem', padding: '2px 8px', borderRadius: 'var(--border-radius-full)', background: 'rgba(239,68,68,0.15)', color: 'var(--danger)', fontWeight: 'bold' }}>
                    {t('alerts.expires')} {item.expirationDate ? new Date(item.expirationDate).toLocaleDateString(i18n.language === 'en' ? 'en-US' : 'pt-BR') : ''}
                  </span>
                </div>
              ))}
              <Button variant="secondary" size="sm" style={{ width: '100%', marginTop: 'var(--space-md)' }} onClick={() => navigate('/pantry')}>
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

        {/* Itens em falta na dispensa */}
        <div className="glass-card" style={{ padding: 'var(--space-md)' }}>
          <h3>{t('alerts.shoppingTitle')}</h3>
          {shoppingList.filter(x => !x.isChecked).length > 0 ? (
            <div style={{ marginTop: 'var(--space-md)' }}>
              {shoppingList.filter(x => !x.isChecked).slice(0, 4).map(item => (
                <div key={item.id} className="flex justify-between items-center" style={{ padding: '8px 0', borderBottom: '1px solid var(--border-color)' }}>
                  <div>
                    <h4 style={{ margin: 0 }}>{item.name}</h4>
                    <span style={{ fontSize: '0.8rem', color: 'var(--text-secondary)' }}>
                      {t('alerts.qtyNeeded')} {item.quantity} {item.unit}
                    </span>
                  </div>
                  <strong style={{ fontSize: '0.9rem', color: 'var(--info)' }}>
                    {item.price && item.price > 0 ? formatCurrency((item.price * item.quantity)) : t('alerts.noPrice')}
                  </strong>
                </div>
              ))}
              <Button variant="secondary" size="sm" style={{ width: '100%', marginTop: 'var(--space-md)' }} onClick={() => navigate('/shoppinglist')}>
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
