import React from 'react';

interface CookingTimerControlsProps {
  timerSeconds: number;
  timerActive: boolean;
  toggleTimer: () => void;
  resetTimer: () => void;
  addTime: (seconds: number) => void;
  styles: Record<string, string>;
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
  return (
    <div className={styles.timerRow}>
      {timerSeconds > 0 ? (
        <>
          <button className={styles.timerBtn} style={{ background: timerActive ? '#f59e0b' : '#22c55e'  }} onClick={toggleTimer}>
            {timerActive ? '⏸' : '▶'}
          </button>
          <span className={styles.timerText}>{formatTime(timerSeconds)}</span>
          <button className={styles.timerBtn} style={{ background: '#ef4444'  }} onClick={resetTimer}>✕</button>
        </>
      ) : (
        <>
          <span className="u-text-xs u-text-secondary u-margin-right-6">⏰</span>
          {[1, 5, 10, 15].map(m => (
            <button key={m} className={styles.presetBtn} onClick={() => addTime(m * 60)}>{`${m}m`}</button>
          ))}
        </>
      )}
    </div>
  );
}
