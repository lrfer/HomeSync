import React from 'react';
import { useTranslation } from 'react-i18next';

interface CookingTimerControlsProps {
  timerSeconds: number;
  timerActive: boolean;
  toggleTimer: () => void;
  resetTimer: () => void;
  addTime: (seconds: number) => void;
  styles: Record<string, React.CSSProperties>;
}

const formatTime = (s: number) => `${Math.floor(s / 60)}:${(s % 60).toString().padStart(2, '0')}`;

export function CookingTimerControls({
  timerSeconds,
  timerActive,
  toggleTimer,
  resetTimer,
  addTime,
  styles
}: CookingTimerControlsProps) {
  const { t } = useTranslation(['recipes']);

  return (
    <div style={styles.timerRow as any}>
      {timerSeconds > 0 ? (
        <>
          <button style={{ ...(styles.timerBtn as any), background: timerActive ? '#f59e0b' : '#22c55e' }} onClick={toggleTimer}>
            {timerActive ? '⏸' : '▶'}
          </button>
          <span style={styles.timerText as any}>{formatTime(timerSeconds)}</span>
          <button style={{ ...(styles.timerBtn as any), background: '#ef4444' }} onClick={resetTimer}>✕</button>
        </>
      ) : (
        <>
          <span style={{ fontSize: '0.75rem', color: 'var(--text-secondary)', marginRight: 6 }}>⏰</span>
          {[1, 5, 10, 15].map(m => (
            <button key={m} style={styles.presetBtn as any} onClick={() => addTime(m * 60)}>{m}m</button>
          ))}
        </>
      )}
    </div>
  );
}
