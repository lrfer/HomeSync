import React from 'react';
import { useTranslation } from 'react-i18next';

interface RecipeStepManagerProps {
  steps: string[];
  setSteps: (steps: string[]) => void;
  stepTimers: (number | null)[];
  setStepTimers: (timers: (number | null)[]) => void;
}

export function RecipeStepManager({
  steps,
  setSteps,
  stepTimers,
  setStepTimers,
}: RecipeStepManagerProps) {
  const { t } = useTranslation(['recipes']);

  function handleAddStep() {
    setSteps([...steps, '']);
    setStepTimers([...stepTimers, null]);
  }

  const handleStepChange = (index: number, val: string) => {
    const nextSteps = [...steps];
    nextSteps[index] = val;
    setSteps(nextSteps);
  };

  const handleStepTimerChange = (index: number, val: number | null) => {
    const nextTimers = [...stepTimers];
    nextTimers[index] = val;
    setStepTimers(nextTimers);
  };

  function handleRemoveStep(index: number) {
    if (steps.length === 1) return;
    setSteps(steps.filter((_, i) => i !== index));
    setStepTimers(stepTimers.filter((_, i) => i !== index));
  }

  return (
    <div className="glass-card u-p-md">
      <h3 className="u-mb-md">{t('step.title')}</h3>

      <div className="flex flex-col gap-sm">
        {steps.map((step, idx) => (
          <div key={idx} className="flex gap-sm items-start u-mb-xs">
            <span className="u-font-bold" style={{ marginTop: 10 }}>{idx + 1}.</span>
            <textarea
              rows={2}
              className="u-flex-1"
              placeholder={t('step.placeholder', { num: idx + 1 })}
              value={step}
              onChange={(e) => handleStepChange(idx, e.target.value)}
            />
            <div className="u-flex" style={{ width: 110, flexDirection: 'column' }}>
              <label className="form-label u-mb-1" style={{ fontSize: '0.65rem', letterSpacing: '0.5px' }}>{t('step.timerLabel')}</label>
              <input
                type="number"
                placeholder={t('step.timerPlaceholder')}
                value={stepTimers[idx] !== null && stepTimers[idx] !== undefined ? Math.round(stepTimers[idx]! / 60) : ''}
                onChange={(e) => {
                  const mins = e.target.value ? parseFloat(e.target.value) : null;
                  handleStepTimerChange(idx, mins !== null ? mins * 60 : null);
                }}
                className="u-text-sm u-text-primary" style={{ padding: '10px 12px', background: 'var(--bg-tertiary)', border: '1px solid rgba(255, 255, 255, 0.08)', borderRadius: 'var(--border-radius-md)', outline: 'none', transition: 'all 0.2s ease' }}
                onFocus={(e) => e.target.style.borderColor = 'var(--accent-primary)'}
                onBlur={(e) => e.target.style.borderColor = 'rgba(255, 255, 255, 0.08)'}
              />
            </div>
            <button
              type="button"
              className="btn btn-danger"
              style={{ padding: '12px 14px', marginTop: 22 }}
              onClick={() => handleRemoveStep(idx)}
            >
              ✕
            </button>
          </div>
        ))}
        <button
          type="button"
          className="btn btn-secondary"
          onClick={handleAddStep}
        >
          {t('step.addBtn')}
        </button>
      </div>
    </div>
  );
}
