import { useTranslation } from 'react-i18next';
import { Button, FormField, NumberInput } from '../ui';
import { parseDecimal } from '../../utils/number';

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
    <div className="glass-card p-md">
      <h3 className="mb-md">{t('step.title')}</h3>

      <div className="stack stack--md">
        {steps.map((step, idx) => (
          <div key={idx} className="stack stack--xs">
            <FormField
              label={`${idx + 1}.`}
              labelAction={
                <div className="row">
                  <span className="text-xs text-secondary">{t('step.timerLabel')}</span>
                  <NumberInput
                    placeholder={t('step.timerPlaceholder')}
                    className="control-sm"
                    style={{ width: 72 }}
                    value={stepTimers[idx] !== null && stepTimers[idx] !== undefined ? String(Math.round(stepTimers[idx]! / 60)) : ''}
                    onChange={(e) => {
                      const mins = parseDecimal(e.target.value);
                      handleStepTimerChange(idx, mins !== null ? mins * 60 : null);
                    }}
                    aria-label={t('step.timerLabel')}
                  />
                  <Button
                    type="button"
                    variant="danger"
                    size="sm"
                    className="btn-icon"
                    disabled={steps.length === 1}
                    onClick={() => handleRemoveStep(idx)}
                    aria-label="✕"
                  >
                    ✕
                  </Button>
                </div>
              }
            >
              <textarea
                rows={2}
                placeholder={t('step.placeholder', { num: idx + 1 })}
                value={step}
                onChange={(e) => handleStepChange(idx, e.target.value)}
              />
            </FormField>
          </div>
        ))}
        <Button type="button" variant="secondary" onClick={handleAddStep}>
          {t('step.addBtn')}
        </Button>
      </div>
    </div>
  );
}
