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
    <div className="grid grid-4 u-gap-md u-mb-lg">
      {macroConfigs.map((macro, idx) => {
        const percent = Math.min(100, Math.max(0, (macro.value / macro.max) * 100));
        const radius = 38;
        const circumference = 2 * Math.PI * radius;
        const offset = circumference - (percent / 100) * circumference;
        return (
          <div key={idx} className="glass-card u-p-md u-flex u-items-center u-justify-center" style={{ flexDirection: 'column', minHeight: '190px' }}>
            <h4 className="u-text-secondary" style={{ margin: '0 0 10px 0', fontSize: '0.82rem', textTransform: 'uppercase', letterSpacing: '1px' }}>{macro.label}</h4>
            <div style={{ position: 'relative', width: '90px', height: '90px' }}>
              <svg viewBox="0 0 100 100" width="100%" height="100%">
                <circle cx="50" cy="50" r={radius} fill="transparent" stroke="rgba(255,255,255,0.04)" strokeWidth="6" />
                <circle cx="50" cy="50" r={radius} fill="transparent" stroke={macro.color} strokeWidth="6"
                  strokeDasharray={circumference} strokeDashoffset={offset} strokeLinecap="round"
                  style={{ transition: 'stroke-dashoffset 0.8s cubic-bezier(0.4, 0, 0.2, 1)' }} transform="rotate(-90 50 50)" />
              </svg>
              <div className="u-flex u-items-center u-justify-center" style={{ position: 'absolute', inset: 0, flexDirection: 'column', lineHeight: '1' }}>
                <span className="u-text-base u-text-primary" style={{ fontWeight: '800' }}>{macro.value}</span>
                <span className="u-text-tertiary" style={{ fontSize: '0.65rem', marginTop: '2px' }}>/ {macro.max}{macro.unit.trim()}</span>
              </div>
            </div>
            <span className="u-text-xs u-text-secondary u-font-medium" style={{ marginTop: '10px' }}>{macro.subtext}</span>
          </div>
        );
      })}
    </div>
  );
}
