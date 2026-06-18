import React from 'react';

interface CookingTimerCircleProps {
  timerActive: boolean;
  timerSeconds: number;
  initialTimerSeconds: number;
  styles: Record<string, React.CSSProperties>;
}

export function CookingTimerCircle({
  timerActive,
  timerSeconds,
  initialTimerSeconds,
  styles,
}: CookingTimerCircleProps) {
  if (!timerActive && timerSeconds === 0) return null;

  const remainingRatio = initialTimerSeconds > 0 ? timerSeconds / initialTimerSeconds : 1;
  const circumference = 2 * Math.PI * 52;
  const formatTime = (s: number) => `${Math.floor(s / 60)}:${(s % 60).toString().padStart(2, '0')}`;

  return (
    <div style={styles.timerCircleWrap}>
      <svg viewBox="0 0 120 120" width="120" height="120" style={{ transform: 'rotate(-90deg)' }}>
        {/* Background track */}
        <circle cx="60" cy="60" r="52" fill="none" stroke="rgba(255,255,255,0.1)" strokeWidth="6" />
        {/* Orange arc: starts full, drains down */}
        <circle
          cx="60"
          cy="60"
          r="52"
          fill="none"
          stroke="#FF6B35"
          strokeWidth="6"
          strokeDasharray={circumference}
          strokeDashoffset={circumference * (1 - remainingRatio)}
          strokeLinecap="round"
          style={{ transition: 'stroke-dashoffset 1s linear' }}
        />
      </svg>
      <div style={{ ...styles.timerCircleText, color: '#FF6B35' } as React.CSSProperties}>
        {formatTime(timerSeconds)}
      </div>
    </div>
  );
}
