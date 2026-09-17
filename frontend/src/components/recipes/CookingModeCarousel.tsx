import React from 'react';
import { useTranslation } from 'react-i18next';
import { CookingTimerCircle } from './CookingTimerCircle';
import styles from './CookingMode.module.css';

interface CookingModeCarouselProps {
  currentStepIndex: number;
  totalSteps: number;
  currentStepText: string;
  timerActive: boolean;
  timerSeconds: number;
  initialTimerSeconds: number;
  handleTouchStart: (e: React.TouchEvent) => void;
  handleTouchEnd: (e: React.TouchEvent) => void;
}

export function CookingModeCarousel({
  currentStepIndex,
  totalSteps,
  currentStepText,
  timerActive,
  timerSeconds,
  initialTimerSeconds,
  handleTouchStart,
  handleTouchEnd
}: CookingModeCarouselProps) {
  const { t } = useTranslation(['recipes']);

  return (
    <div
      className={styles.mainContent}
      onTouchStart={handleTouchStart}
      onTouchEnd={handleTouchEnd}
    >
      <span className={styles.stepLabel}>
        {t('cooking.stepOf', { current: currentStepIndex + 1, total: totalSteps })}
      </span>
      <p className={styles.stepText}>{currentStepText}</p>

      <div className={styles.swipeHint}>
        {t('cooking.swipeHint')}
      </div>

      {/* Anel do timer: começa cheio e esvazia com o tempo */}
      <CookingTimerCircle
        timerActive={timerActive}
        timerSeconds={timerSeconds}
        initialTimerSeconds={initialTimerSeconds}
      />
    </div>
  );
}
