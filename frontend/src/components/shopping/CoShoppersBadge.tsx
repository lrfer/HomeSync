import { useTranslation } from 'react-i18next';
import { Stack } from '../ui';

interface CoShopper {
  userName: string;
  timestamp: number;
}

interface CoShoppersBadgeProps {
  activeCoShoppers: Record<string, CoShopper>;
}

export function CoShoppersBadge({ activeCoShoppers }: CoShoppersBadgeProps) {
  const { t } = useTranslation(['shopping']);
  if (Object.keys(activeCoShoppers).length === 0) return null;

  return (
    <Stack direction="row" align="center" gap="8px" style={{ background: 'var(--bg-secondary)', padding: '6px 12px', borderRadius: '20px', border: 'var(--glass-border)' }}>
      <span style={{ fontSize: '0.75rem', color: 'var(--text-secondary)' }}>{t('list.coShoppers')}</span>
      <Stack direction="row">
        {Object.entries(activeCoShoppers).map(([uid, shopper]) => (
          <Stack
            key={uid}
            direction="row"
            align="center"
            justify="center"
            title={shopper.userName}
            style={{
              width: '26px',
              height: '26px',
              borderRadius: '50%',
              background: 'linear-gradient(135deg, #a78bfa, #7c3aed)',
              color: '#ffffff',
              fontSize: '0.75rem',
              fontWeight: 'bold',
              border: '2px solid var(--bg-primary)',
              boxShadow: 'var(--shadow-sm)',
              marginLeft: '-6px'
            }}
          >
            {shopper.userName.substring(0, 2).toUpperCase()}
          </Stack>
        ))}
      </Stack>
    </Stack>
  );
}
