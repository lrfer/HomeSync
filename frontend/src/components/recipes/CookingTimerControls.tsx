import { Button, Chip } from '../ui';
import styles from './CookingMode.module.css';

interface CookingTimerControlsProps {
  timerSeconds: number;
  timerActive: boolean;
  toggleTimer: () => void;
  resetTimer: () => void;
  addTime: (seconds: number) => void;
}

const formatTime = (s: number) => `${Math.floor(s / 60)}:${(s % 60).toString().padStart(2, '0')}`;

export function CookingTimerControls({
  timerSeconds,
  timerActive,
  toggleTimer,
  resetTimer,
  addTime,
}: CookingTimerControlsProps) {
  return (
    <div className={styles.timerRow}>
      {timerSeconds > 0 ? (
        <>
          <Button
            variant={timerActive ? 'secondary' : 'success'}
            size="sm"
            className="btn-icon"
            onClick={toggleTimer}
            aria-label={timerActive ? 'pause' : 'play'}
          >
            {timerActive ? '⏸' : '▶'}
          </Button>
          <span className={styles.timerText}>{formatTime(timerSeconds)}</span>
          <Button variant="danger" size="sm" className="btn-icon" onClick={resetTimer} aria-label="reset">
            ✕
          </Button>
        </>
      ) : (
        <>
          <span className="text-xs text-secondary" aria-hidden="true">⏰</span>
          {[1, 5, 10, 15].map(m => (
            <Chip key={m} variant="option" type="button" onClick={() => addTime(m * 60)}>{`${m}m`}</Chip>
          ))}
        </>
      )}
    </div>
  );
}
