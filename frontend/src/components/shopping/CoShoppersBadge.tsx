import { useTranslation } from 'react-i18next';
import { Stack } from '../ui';
import styles from './CoShoppersBadge.module.css';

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
    <Stack direction="row" align="center" gap="8px" className={styles.badgeContainer}>
      <span className={styles.coShoppersLabel}>{t('list.coShoppers')}</span>
      <Stack direction="row">
        {Object.entries(activeCoShoppers).map(([uid, shopper]) => (
          <Stack
            key={uid}
            direction="row"
            align="center"
            justify="center"
            title={shopper.userName}
            className={styles.avatar}
          >
            {shopper.userName.substring(0, 2).toUpperCase()}
          </Stack>
        ))}
      </Stack>
    </Stack>
  );
}

