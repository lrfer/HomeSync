import React, { useState } from 'react';
import { PantryItem } from '../../types';
import { useTranslation } from 'react-i18next';
import { formatCurrency } from '../../i18n/format';

interface PantryStockListProps {
  items: PantryItem[];
  loading: boolean;
  onUpdateQty: (item: PantryItem, change: number) => Promise<void>;
  onDelete: (id: string) => void;
  onCorrectMacros: (item: PantryItem) => void;
}

export function PantryStockList({
  items,
  loading,
  onUpdateQty,
  onDelete,
  onCorrectMacros,
}: PantryStockListProps) {
  const { t } = useTranslation(['pantry', 'common']);
  const [selectedTypeTab, setSelectedTypeTab] = useState<'Food' | 'Hygiene' | 'Cleaning' | 'Others'>('Food');

  const filteredItems = items.filter(item => (item.type || 'Food') === selectedTypeTab);

  return (
    <div className="glass-card" style={{ padding: 'var(--space-md)' }}>
      <h3>{t('stock.title')}</h3>

      {/* Abas internas para agrupar por tipo */}
      <div className="tab-bar" style={{ margin: '12px 0' }}>
        {(['Food', 'Hygiene', 'Cleaning', 'Others'] as const).map(tab => {
          const labels = { Food: t('stock.tabFood'), Hygiene: t('stock.tabHygiene'), Cleaning: t('stock.tabCleaning'), Others: t('stock.tabOthers') };
          const isSelected = selectedTypeTab === tab;
          return (
            <button
              key={tab}
              className={`tab-bar-btn ${isSelected ? 'active' : ''}`}
              onClick={() => setSelectedTypeTab(tab)}
              style={{ padding: '6px' }}
            >
              {labels[tab]}
            </button>
          );
        })}
      </div>

      {loading ? (
        <div className="skeleton" style={{ height: 200, width: '100%', marginTop: 'var(--space-md)' }} />
      ) : filteredItems.length > 0 ? (
        <div style={{ marginTop: 'var(--space-md)' }}>
          {filteredItems.map(item => {
            const isExpiringSoon = item.expirationDate && (new Date(item.expirationDate).getTime() - new Date().getTime() < 3 * 24 * 60 * 60 * 1000);
            return (
              <div key={item.id} className="flex justify-between items-center" style={{ padding: '10px 0', borderBottom: '1px solid var(--border-color)' }}>
                <div>
                  <h4 style={{ margin: 0, display: 'flex', alignItems: 'center', gap: '8px', flexWrap: 'wrap' }}>
                    {item.name}
                    {isExpiringSoon && <span style={{ color: 'var(--accent-danger)', fontSize: '0.8rem' }}>{t('stock.expiringSoon')}</span>}
                    {item.type === 'Food' && item.isGenericMacros && (
                      <span 
                        style={{ 
                          color: '#d48a08', 
                          background: 'rgba(243, 156, 18, 0.15)',
                          padding: '2px 8px',
                          borderRadius: '4px',
                          border: '1px solid #f39c12',
                          fontSize: '0.78rem',
                          cursor: 'pointer',
                          fontWeight: '600'
                        }}
                        title={t('stock.genericMacrosTooltip')}
                        onClick={() => onCorrectMacros(item)}
                      >
                        {t('stock.genericMacrosLabel')}
                      </span>
                    )}
                  </h4>
                  <div style={{ fontSize: '0.85rem', color: 'var(--text-secondary)', marginTop: 4 }}>
                    {t('stock.quantity')} {item.quantity} {item.unit}
                    {item.price && item.price > 0 && ` | ${t('stock.price')} ${formatCurrency(item.price)}`}
                    {item.expirationDate && ` | ${t('stock.expiration')} ${new Date(item.expirationDate).toLocaleDateString()}`}
                    {item.barcode && ` | ${t('stock.ean')} ${item.barcode}`}
                  </div>
                </div>
                <div className="flex gap-sm" style={{ alignItems: 'center' }}>
                  {(() => {
                    const step = (item.unit === 'g' || item.unit === 'ml') ? 100 : 1;
                    return (
                      <>
                        <button
                          className="btn btn-secondary btn-sm"
                          style={{ padding: '2px 6px', minWidth: '36px', height: '26px', fontSize: '0.75rem', display: 'inline-flex', alignItems: 'center', justifyContent: 'center' }}
                          onClick={() => onUpdateQty(item, -step)}
                        >
                          -{step}
                        </button>
                        <button
                          className="btn btn-secondary btn-sm"
                          style={{ padding: '2px 6px', minWidth: '36px', height: '26px', fontSize: '0.75rem', display: 'inline-flex', alignItems: 'center', justifyContent: 'center' }}
                          onClick={() => onUpdateQty(item, step)}
                        >
                          +{step}
                        </button>
                      </>
                    );
                  })()}
                  <button
                    className="btn btn-danger btn-sm"
                    style={{ padding: '2px 6px', minWidth: '26px', height: '26px', fontSize: '0.75rem', display: 'inline-flex', alignItems: 'center', justifyContent: 'center' }}
                    onClick={() => onDelete(item.id!)}
                  >
                    ✕
                  </button>
                </div>
              </div>
            );
          })}
        </div>
      ) : (
        <div className="empty-state" style={{ padding: 'var(--space-lg) 0' }}>
          <div className="empty-state-icon">🧊</div>
          <p>{t('stock.empty')}</p>
        </div>
      )}
    </div>
  );
}
