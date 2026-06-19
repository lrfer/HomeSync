interface CoShopper {
  userName: string;
  timestamp: number;
}

import { useTranslation } from 'react-i18next';

interface CoShoppersBadgeProps {
  activeCoShoppers: Record<string, CoShopper>;
}

export function CoShoppersBadge({ activeCoShoppers }: CoShoppersBadgeProps) {
  const { t } = useTranslation(['shopping']);
  if (Object.keys(activeCoShoppers).length === 0) return null;

  return (
    <div style={{ display: 'flex', alignItems: 'center', gap: '8px', background: 'var(--bg-secondary)', padding: '6px 12px', borderRadius: '20px', border: 'var(--glass-border)' }}>
      <span style={{ fontSize: '0.75rem', color: 'var(--text-secondary)' }}>{t('list.coShoppers')}</span>
      <div style={{ display: 'flex', gap: '-6px' }}>
        {Object.entries(activeCoShoppers).map(([uid, shopper]) => (
          <div
            key={uid}
            title={shopper.userName}
            style={{
              width: '26px',
              height: '26px',
              borderRadius: '50%',
              background: 'linear-gradient(135deg, #a78bfa, #7c3aed)',
              color: '#ffffff',
              display: 'flex',
              alignItems: 'center',
              justifyContent: 'center',
              fontSize: '0.75rem',
              fontWeight: 'bold',
              border: '2px solid var(--bg-primary)',
              boxShadow: 'var(--shadow-sm)',
              marginLeft: '-6px'
            }}
          >
            {shopper.userName.substring(0, 2).toUpperCase()}
          </div>
        ))}
      </div>
    </div>
  );
}
