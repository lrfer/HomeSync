import { DietLog } from '../../types';
import { useTranslation } from 'react-i18next';

interface Totals {
  calories: number;
  carbs: number;
  proteins: number;
  fats: number;
}

interface DietMacroRingsProps {
  showMacros: boolean;
  totals: Totals;
  calorieGoal: number;
  log: DietLog | null;
}

export function DietMacroRings({ showMacros, totals, calorieGoal, log }: DietMacroRingsProps) {
  const { t } = useTranslation(['diet']);

  if (!showMacros) return null;

  const macroConfigs = [
    { label: t('rings.calories'), value: totals.calories, max: calorieGoal || 2000, color: 'var(--accent-primary)', unit: ' kcal', subtext: t('rings.dailyEnergy') },
    { label: t('rings.carbs'), value: totals.carbs, max: log?.carbGoal || 250, color: 'var(--accent-secondary)', unit: 'g', subtext: t('rings.kcal', { kcal: totals.carbs * 4 }) },
    { label: t('rings.proteins'), value: totals.proteins, max: log?.proteinGoal || 120, color: 'var(--accent-tertiary)', unit: 'g', subtext: t('rings.kcal', { kcal: totals.proteins * 4 }) },
    { label: t('rings.fats'), value: totals.fats, max: log?.fatGoal || 65, color: 'var(--success)', unit: 'g', subtext: t('rings.kcal', { kcal: totals.fats * 9 }) }
  ];

  return (
    <div className="grid grid-4 u-gap-md mb-lg" style={{ gridTemplateColumns: 'repeat(auto-fit, minmax(150px, 1fr))' }}>
      {macroConfigs.map((macro, idx) => {
        const percent = Math.min(100, Math.max(0, (macro.value / macro.max) * 100));
        const radius = 38;
        const circumference = 2 * Math.PI * radius;
        const offset = circumference - (percent / 100) * circumference;
        return (
          <div key={idx} className="glass-card p-md stack text-center" style={{ alignItems: 'center', gap: 6 }}>
            <span className="stat-card-label">{macro.label}</span>
            <div style={{ position: 'relative', width: 90, height: 90 }}>
              <svg viewBox="0 0 100 100" width="100%" height="100%">
                <circle cx="50" cy="50" r={radius} fill="transparent" stroke="var(--border-color)" strokeWidth="6" />
                <circle cx="50" cy="50" r={radius} fill="transparent" stroke={macro.color} strokeWidth="6"
                  strokeDasharray={circumference} strokeDashoffset={offset} strokeLinecap="round"
                  className="transition-svg-stroke" transform="rotate(-90 50 50)" />
              </svg>
              <div className="stack" style={{ position: 'absolute', inset: 0, alignItems: 'center', justifyContent: 'center', gap: 2, lineHeight: 1 }}>
                <span className="text-base font-bold">{macro.value}</span>
                <span className="text-tertiary text-xs">/ {macro.max}{macro.unit.trim()}</span>
              </div>
            </div>
            <span className="text-xs text-secondary font-medium">{macro.subtext}</span>
          </div>
        );
      })}
    </div>
  );
}
