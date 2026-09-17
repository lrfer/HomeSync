import styles from './CookingMode.module.css';

interface CookingTimerCircleProps {
  timerActive: boolean;
  timerSeconds: number;
  initialTimerSeconds: number;
}

export function CookingTimerCircle({
  timerActive,
  timerSeconds,
  initialTimerSeconds,
}: CookingTimerCircleProps) {
  if (!timerActive && timerSeconds === 0) return null;

  const remainingRatio = initialTimerSeconds > 0 ? timerSeconds / initialTimerSeconds : 1;
  const circumference = 2 * Math.PI * 52;
  const formatTime = (s: number) => `${Math.floor(s / 60)}:${(s % 60).toString().padStart(2, '0')}`;

  return (
    <div className={styles.timerCircleWrap} role="timer" aria-live="off">
      <svg viewBox="0 0 120 120" width="120" height="120" className={styles.timerCircleSvg}>
        <circle cx="60" cy="60" r="52" fill="none" strokeWidth="6" className={styles.timerCircleTrack} />
        <circle
          cx="60"
          cy="60"
          r="52"
          fill="none"
          strokeWidth="6"
          strokeDasharray={circumference}
          strokeDashoffset={circumference * (1 - remainingRatio)}
          strokeLinecap="round"
          className={styles.timerCircleArc}
        />
      </svg>
      <div className={styles.timerCircleText}>
        {formatTime(timerSeconds)}
      </div>
    </div>
  );
}
