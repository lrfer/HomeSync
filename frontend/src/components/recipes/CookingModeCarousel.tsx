import React from 'react';
import { useTranslation } from 'react-i18next';
import { CookingTimerCircle } from './CookingTimerCircle';

interface CookingModeCarouselProps {
  currentStepIndex: number;
  totalSteps: number;
  currentStepText: string;
  timerActive: boolean;
  timerSeconds: number;
  initialTimerSeconds: number;
  styles: Record<string, string>;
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
  styles,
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

      {/* Swipe hint */}
      <div className={styles.swipeHint}>
        {t('cooking.swipeHint')}
      </div>

      {/* Timer circular display - starts FULL orange, drains as time passes */}
      <CookingTimerCircle
        timerActive={timerActive}
        timerSeconds={timerSeconds}
        initialTimerSeconds={initialTimerSeconds}
        styles={styles}
      />
    </div>
  );
}
