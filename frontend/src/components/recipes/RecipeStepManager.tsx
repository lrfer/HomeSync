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
            <span className="u-font-bold u-margin-top-10">{idx + 1}.</span>
            <textarea
              rows={2}
              className="u-flex-1"
              placeholder={t('step.placeholder', { num: idx + 1 })}
              value={step}
              onChange={(e) => handleStepChange(idx, e.target.value)}
            />
            <div className="u-flex u-width-110 u-flex-direction-column">
              <label className="form-label u-mb-1 u-font-size-0-65rem u-letter-spacing-0-5px">{t('step.timerLabel')}</label>
              <input
                type="number"
                placeholder={t('step.timerPlaceholder')}
                value={stepTimers[idx] !== null && stepTimers[idx] !== undefined ? Math.round(stepTimers[idx]! / 60) : ''}
                onChange={(e) => {
                  const mins = e.target.value ? parseFloat(e.target.value) : null;
                  handleStepTimerChange(idx, mins !== null ? mins * 60 : null);
                }}
                className="u-text-sm u-text-primary u-padding-10px-12px u-background-bg-tertiary u-border-1px-solid-rgba-255-255-255-0-08 u-border-radius-border-radius-md u-outline-none u-transition-all-0-2s-ease"
                onFocus={(e) => e.target.style.borderColor = 'var(--accent-primary)'}
                onBlur={(e) => e.target.style.borderColor = 'rgba(255, 255, 255, 0.08)'}
              />
            </div>
            <button
              type="button"
              className="btn btn-danger u-padding-12px-14px u-margin-top-22"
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
