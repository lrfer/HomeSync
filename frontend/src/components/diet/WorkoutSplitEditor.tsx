import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import type { RoutineExercise, WorkoutRoutine, WorkoutSet, WorkoutSetType, WorkoutSplit } from '../../types';
import { Button, Dialog, FormField, NumberInput } from '../ui';
import {
  MUSCLE_GROUPS, SET_TYPES, formatReps, moveItem, newExercise, newRoutine, newSet,
  parseReps, parseWeight, validateSplit,
} from '../../utils/workoutSplit';

interface WorkoutSplitEditorProps {
  /** Rascunho inicial (divisão existente ou vinda de um modelo). null = fechado. */
  initial: WorkoutSplit | null;
  saving: boolean;
  onCancel: () => void;
  onSave: (split: WorkoutSplit) => void;
}

interface SetRowProps {
  set: WorkoutSet;
  index: number;
  onChange: (set: WorkoutSet) => void;
  onRemove: () => void;
}

/** Os campos de texto só viram número no blur: "8-" no meio da digitação não pode ser rejeitado. */
function SetRow({ set, index, onChange, onRemove }: SetRowProps) {
  const { t } = useTranslation(['diet', 'common']);
  const repsFromProps = formatReps(set);
  const weightFromProps = set.weightKg != null ? String(set.weightKg) : '';
  const [repsText, setRepsText] = useState(repsFromProps);
  const [weightText, setWeightText] = useState(weightFromProps);
  const [repsInvalid, setRepsInvalid] = useState(false);

  // As linhas usam o índice como key: ao remover uma série do meio, a linha passa a mostrar a
  // série seguinte — o texto local precisa acompanhar o valor que veio de cima.
  useEffect(() => { setRepsText(repsFromProps); setRepsInvalid(false); }, [repsFromProps]);
  useEffect(() => { setWeightText(weightFromProps); }, [weightFromProps]);

  const label = t('workout.editor.setHeader') + ` ${index + 1}`;
  return (
    <div className="set-row">
      <span className="set-row-index">{index + 1}</span>
      <select
        className="control-sm"
        aria-label={`${label} — ${t('workout.editor.typeHeader')}`}
        value={set.type}
        onChange={(e) => onChange({ ...set, type: e.target.value as WorkoutSetType })}
      >
        {SET_TYPES.map((type) => <option key={type} value={type}>{t(`workout.setTypes.${type}`)}</option>)}
      </select>
      <input
        className="control-sm"
        type="text"
        inputMode="numeric"
        aria-label={`${label} — ${t('workout.editor.repsHeader')}`}
        aria-invalid={repsInvalid || undefined}
        title={repsInvalid ? t('workout.errors.invalidReps') : undefined}
        placeholder={t('workout.editor.repsPlaceholder')}
        value={repsText}
        onChange={(e) => setRepsText(e.target.value)}
        onBlur={() => {
          const parsed = parseReps(repsText);
          setRepsInvalid(parsed === null);
          if (parsed) onChange({ ...set, ...parsed });
        }}
      />
      <NumberInput
        className="control-sm"
        aria-label={`${label} — ${t('workout.editor.weightHeader')}`}
        value={weightText}
        onChange={(e) => setWeightText(e.target.value)}
        onBlur={() => {
          const weight = parseWeight(weightText);
          setWeightText(weight != null ? String(weight) : '');
          onChange({ ...set, weightKg: weight });
        }}
      />
      <Button variant="ghost" size="sm" className="btn-icon" onClick={onRemove} aria-label={t('workout.editor.removeSet')}>✕</Button>
    </div>
  );
}

interface ExerciseBlockProps {
  exercise: RoutineExercise;
  index: number;
  total: number;
  onChange: (patch: Partial<RoutineExercise>) => void;
  onMove: (delta: -1 | 1) => void;
  onRemove: () => void;
}

function ExerciseBlock({ exercise, index, total, onChange, onMove, onRemove }: ExerciseBlockProps) {
  const { t } = useTranslation(['diet', 'common']);
  const setSets = (sets: WorkoutSet[]) => onChange({ sets });
  const restFromProps = exercise.restSeconds != null ? String(exercise.restSeconds) : '';
  const [restText, setRestText] = useState(restFromProps);
  // key por índice: ver o comentário em SetRow.
  useEffect(() => { setRestText(restFromProps); }, [restFromProps]);

  return (
    <div className="list-row--card stack stack--xs">
      <div className="row">
        <input
          className="grow"
          type="text"
          maxLength={100}
          value={exercise.name}
          placeholder={t('workout.editor.exerciseNamePlaceholder')}
          aria-label={t('workout.editor.exerciseNamePlaceholder')}
          onChange={(e) => onChange({ name: e.target.value })}
        />
        <Button variant="ghost" size="sm" className="btn-icon" onClick={() => onMove(-1)} disabled={index === 0} aria-label={t('workout.moveUp')}>▲</Button>
        <Button variant="ghost" size="sm" className="btn-icon" onClick={() => onMove(1)} disabled={index === total - 1} aria-label={t('workout.moveDown')}>▼</Button>
        <Button variant="danger" size="sm" className="btn-icon" onClick={onRemove} aria-label={t('workout.editor.removeExercise')}>✕</Button>
      </div>
      <div className="form-row form-row--2">
        <FormField label={t('workout.editor.muscleLabel')}>
          <select className="control-sm" value={exercise.muscleGroup} onChange={(e) => onChange({ muscleGroup: e.target.value })}>
            {MUSCLE_GROUPS.map((m) => <option key={m} value={m}>{t(`workout.muscles.${m}`)}</option>)}
          </select>
        </FormField>
        <FormField label={t('workout.editor.restLabel')}>
          <NumberInput
            className="control-sm"
            value={restText}
            onChange={(e) => setRestText(e.target.value)}
            onBlur={() => {
              const value = parseInt(restText, 10);
              const rest = Number.isFinite(value) ? Math.min(3600, Math.max(0, value)) : null;
              setRestText(rest != null ? String(rest) : '');
              onChange({ restSeconds: rest });
            }}
          />
        </FormField>
      </div>

      <div className="set-row set-row--head" aria-hidden="true">
        <span className="set-row-index">{t('workout.editor.setHeader')}</span>
        <span>{t('workout.editor.typeHeader')}</span>
        <span>{t('workout.editor.repsHeader')}</span>
        <span>{t('workout.editor.weightHeader')}</span>
        <span />
      </div>
      {exercise.sets.map((set, i) => (
        <SetRow
          key={i}
          set={set}
          index={i}
          onChange={(next) => setSets(exercise.sets.map((s, j) => (j === i ? next : s)))}
          onRemove={() => setSets(exercise.sets.filter((_, j) => j !== i))}
        />
      ))}
      <Button variant="ghost" size="sm" onClick={() => setSets([...exercise.sets, newSet(exercise.sets[exercise.sets.length - 1])])}>
        {t('workout.editor.addSetBtn')}
      </Button>
    </div>
  );
}

interface RoutineCardProps {
  routine: WorkoutRoutine;
  index: number;
  total: number;
  onChange: (patch: Partial<WorkoutRoutine>) => void;
  onMove: (delta: -1 | 1) => void;
  onRemove: () => void;
}

function RoutineCard({ routine, index, total, onChange, onMove, onRemove }: RoutineCardProps) {
  const { t } = useTranslation(['diet', 'common']);
  const setExercises = (exercises: RoutineExercise[]) => onChange({ exercises });
  const updateExercise = (i: number, patch: Partial<RoutineExercise>) =>
    setExercises(routine.exercises.map((ex, j) => (j === i ? { ...ex, ...patch } : ex)));

  return (
    <div className="glass-card p-md stack" data-testid="routine-card">
      <div className="row">
        <span className="tag shrink-0">{index + 1}</span>
        <input
          className="grow"
          type="text"
          maxLength={100}
          value={routine.title}
          placeholder={t('workout.editor.routineNamePlaceholder')}
          aria-label={t('workout.editor.routineNamePlaceholder')}
          onChange={(e) => onChange({ title: e.target.value })}
        />
        <Button variant="ghost" className="btn-icon" onClick={() => onMove(-1)} disabled={index === 0} aria-label={t('workout.moveUp')}>▲</Button>
        <Button variant="ghost" className="btn-icon" onClick={() => onMove(1)} disabled={index === total - 1} aria-label={t('workout.moveDown')}>▼</Button>
        <Button variant="danger" className="btn-icon" onClick={onRemove} aria-label={t('workout.editor.removeRoutine')}>✕</Button>
      </div>

      {routine.exercises.map((exercise, i) => (
        <ExerciseBlock
          key={i}
          exercise={exercise}
          index={i}
          total={routine.exercises.length}
          onChange={(patch) => updateExercise(i, patch)}
          onMove={(delta) => setExercises(moveItem(routine.exercises, i, delta))}
          onRemove={() => setExercises(routine.exercises.filter((_, j) => j !== i))}
        />
      ))}

      <Button variant="secondary" size="sm" onClick={() => setExercises([...routine.exercises, newExercise()])}>
        {t('workout.editor.addExerciseBtn')}
      </Button>
    </div>
  );
}

/**
 * Editor de uma divisão inteira: nome, dias em ordem e, em cada dia, exercícios com as séries
 * planejadas. Tudo fica no rascunho local até "Salvar" — um PUT só, como o servidor espera.
 */
export function WorkoutSplitEditor({ initial, saving, onCancel, onSave }: WorkoutSplitEditorProps) {
  const { t } = useTranslation(['diet', 'common']);
  const [draft, setDraft] = useState<WorkoutSplit | null>(initial);
  const [errors, setErrors] = useState<string[]>([]);

  useEffect(() => {
    setDraft(initial);
    setErrors([]);
  }, [initial]);

  if (!draft) return null;

  const setRoutines = (routines: WorkoutRoutine[]) => setDraft({ ...draft, routines });
  const updateRoutine = (index: number, patch: Partial<WorkoutRoutine>) =>
    setRoutines(draft.routines.map((r, i) => (i === index ? { ...r, ...patch } : r)));

  function handleSave() {
    const found = validateSplit(draft!);
    setErrors(found);
    if (found.length === 0) onSave(draft!);
  }

  return (
    <Dialog
      open
      onClose={onCancel}
      variant="sheet"
      size="lg"
      disableDismiss={saving}
      title={draft.id ? t('workout.editor.editTitle') : t('workout.editor.newTitle')}
      footer={
        <>
          <Button variant="secondary" onClick={onCancel} disabled={saving}>{t('workout.editor.cancel')}</Button>
          <Button variant="primary" onClick={handleSave} disabled={saving}>
            {saving ? t('workout.editor.saving') : t('workout.editor.save')}
          </Button>
        </>
      }
    >
      <div className="stack stack--md">
        {errors.length > 0 && (
          <div className="notice notice--danger" role="alert">
            {errors.map((key) => <div key={key}>{t(key)}</div>)}
          </div>
        )}

        <FormField label={t('workout.editor.nameLabel')} htmlFor="split-title" required>
          <input
            id="split-title"
            type="text"
            maxLength={100}
            value={draft.title}
            placeholder={t('workout.editor.namePlaceholder')}
            onChange={(e) => setDraft({ ...draft, title: e.target.value })}
          />
        </FormField>
        <FormField label={t('workout.editor.notesLabel')} htmlFor="split-notes">
          <input
            id="split-notes"
            type="text"
            maxLength={255}
            value={draft.notes ?? ''}
            onChange={(e) => setDraft({ ...draft, notes: e.target.value || null })}
          />
        </FormField>

        <div>
          <h3 className="m-0">{t('workout.editor.routinesTitle')}</h3>
          <p className="text-sm text-secondary">{t('workout.editor.routinesHint')}</p>
        </div>

        {draft.routines.map((routine, index) => (
          <RoutineCard
            key={routine.id || `new-${index}`}
            routine={routine}
            index={index}
            total={draft.routines.length}
            onChange={(patch) => updateRoutine(index, patch)}
            onMove={(delta) => setRoutines(moveItem(draft.routines, index, delta))}
            onRemove={() => setRoutines(draft.routines.filter((_, i) => i !== index))}
          />
        ))}

        <Button variant="secondary" onClick={() => setRoutines([...draft.routines, newRoutine()])}>
          {t('workout.editor.addRoutineBtn')}
        </Button>
      </div>
    </Dialog>
  );
}
