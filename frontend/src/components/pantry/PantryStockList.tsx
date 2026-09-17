import { useState } from 'react';
import { PantryItem } from '../../types';
import { useTranslation } from 'react-i18next';
import { formatCurrency } from '../../i18n/format';
import { Button } from '../ui';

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
  // Instante de referência fixado na montagem: Date.now() dentro do render é impuro (lint).
  const [now] = useState(() => Date.now());

  const filteredItems = items.filter(item => (item.type || 'Food') === selectedTypeTab);

  return (
    <div className="glass-card p-md">
      <h3>{t('stock.title')}</h3>

      {/* Abas internas para agrupar por tipo */}
      <div className="tab-bar mt-sm">
        {(['Food', 'Hygiene', 'Cleaning', 'Others'] as const).map(tab => {
          const labels = { Food: t('stock.tabFood'), Hygiene: t('stock.tabHygiene'), Cleaning: t('stock.tabCleaning'), Others: t('stock.tabOthers') };
          const isSelected = selectedTypeTab === tab;
          return (
            <button
              key={tab}
              className={`tab-bar-btn ${isSelected ? 'active' : ''}`}
              onClick={() => setSelectedTypeTab(tab)}
            >
              {labels[tab]}
            </button>
          );
        })}
      </div>

      {loading ? (
        <div className="skeleton w-full mt-md u-height-200" />
      ) : filteredItems.length > 0 ? (
        <div className="mt-sm">
          {filteredItems.map(item => {
            const isExpiringSoon = item.expirationDate && (new Date(item.expirationDate).getTime() - now < 3 * 24 * 60 * 60 * 1000);
            const step = (item.unit === 'g' || item.unit === 'ml') ? 100 : 1;
            const details = [
              `${t('stock.quantity')} ${item.quantity} ${item.unit}`,
              item.price && item.price > 0 ? `${t('stock.price')} ${formatCurrency(item.price)}` : null,
              item.expirationDate ? `${t('stock.expiration')} ${new Date(item.expirationDate).toLocaleDateString()}` : null,
              item.barcode ? `${t('stock.ean')} ${item.barcode}` : null,
            ].filter(Boolean);
            return (
              <div key={item.id} className="list-row">
                <div className="list-row-main">
                  <h4 className="list-row-title">
                    <span className="text-capitalize">{item.name}</span>
                    {isExpiringSoon && <span className="tag tag-danger">{t('stock.expiringSoon')}</span>}
                    {item.type === 'Food' && item.isGenericMacros && (
                      <button
                        type="button"
                        className="tag tag-warning"
                        title={t('stock.genericMacrosTooltip')}
                        onClick={() => onCorrectMacros(item)}
                      >
                        {t('stock.genericMacrosLabel')}
                      </button>
                    )}
                  </h4>
                  <div className="list-row-meta">{details.join(' · ')}</div>
                </div>
                <div className="list-row-actions">
                  <Button variant="secondary" size="sm" onClick={() => onUpdateQty(item, -step)} aria-label={`-${step}`}>
                    -{step}
                  </Button>
                  <Button variant="secondary" size="sm" onClick={() => onUpdateQty(item, step)} aria-label={`+${step}`}>
                    +{step}
                  </Button>
                  <Button variant="danger" size="sm" className="btn-icon" onClick={() => onDelete(item.id!)} aria-label={t('common:action.delete')}>
                    ✕
                  </Button>
                </div>
              </div>
            );
          })}
        </div>
      ) : (
        <div className="empty-state">
          <div className="empty-state-icon">🧊</div>
          <p>{t('stock.empty')}</p>
        </div>
      )}
    </div>
  );
}
