import { useCallback, useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { workoutsApi } from '../../services/api';
import type { WorkoutSplit } from '../../types';
import { useSnackbar } from '../../context/SnackbarContext';
import { showMessage } from '../../utils/showMessage';
import { getErrorMessage } from '../../utils/getErrorMessage';
import { ConfirmDialog } from '../ConfirmDialog';
import { Button, Chip, PageHeader } from '../ui';
import { WorkoutSplitEditor } from './WorkoutSplitEditor';
import {
  SPLIT_TEMPLATES, type SplitTemplateKey, moveItem, splitFromTemplate, workingSetCount,
} from '../../utils/workoutSplit';

interface WorkoutSplitsProps {
  profileId: string | null;
}

/**
 * Lista de divisões de treino (no Hevy: as pastas de rotinas). Cada divisão mostra os dias em
 * ordem; a lista é reordenável e a divisão nova entra no topo.
 */
export function WorkoutSplits({ profileId }: WorkoutSplitsProps) {
  const { t } = useTranslation(['diet', 'common']);
  const { showSnackbar } = useSnackbar();
  const alert = (msg: string) => showMessage(showSnackbar, msg);

  const [splits, setSplits] = useState<WorkoutSplit[]>([]);
  const [loading, setLoading] = useState(true);
  const [editing, setEditing] = useState<WorkoutSplit | null>(null);
  const [saving, setSaving] = useState(false);
  const [deleting, setDeleting] = useState<WorkoutSplit | null>(null);

  const [loadError, setLoadError] = useState<string | null>(null);

  // A carga só pode depender do perfil: se dependesse de `t`/`alert` (identidade nova a cada
  // render em alguns ambientes), cada render buscaria de novo e apagaria o que acabou de ser
  // criado ou excluído na tela. Por isso o erro vira estado e é traduzido no render.
  const load = useCallback(async () => {
    setLoading(true);
    setLoadError(null);
    try {
      setSplits(await workoutsApi.getSplits() || []);
    } catch (err: unknown) {
      setSplits([]);
      setLoadError(getErrorMessage(err));
    }
    setLoading(false);
  }, []);

  useEffect(() => { load(); }, [load, profileId]);

  function startFromTemplate(key: SplitTemplateKey) {
    setEditing(splitFromTemplate(key, t(`workout.templates.${key}`), (day) => t(`workout.days.${day}`)));
  }

  async function handleSave(split: WorkoutSplit) {
    setSaving(true);
    try {
      if (split.id) {
        const saved = await workoutsApi.updateSplit(split.id, split);
        setSplits((current) => current.map((s) => (s.id === saved.id ? saved : s)));
      } else {
        const saved = await workoutsApi.createSplit(split);
        setSplits((current) => [saved, ...current]); // o servidor também põe no topo
      }
      setEditing(null);
      alert(t('workout.saveSuccess'));
    } catch (err: unknown) {
      alert(t('workout.saveError') + getErrorMessage(err));
    } finally {
      setSaving(false);
    }
  }

  async function handleMove(index: number, delta: -1 | 1) {
    const previous = splits;
    const next = moveItem(splits, index, delta);
    if (next === splits) return;
    setSplits(next); // otimista: a troca de posição é imediata
    try {
      setSplits(await workoutsApi.reorder(next.map((s) => s.id!)));
    } catch (err: unknown) {
      setSplits(previous);
      alert(t('workout.reorderError') + getErrorMessage(err));
      // Lista mudou em outro aparelho: recarrega para a próxima tentativa partir do atual.
      load();
    }
  }

  async function confirmDelete() {
    const target = deleting;
    setDeleting(null);
    if (!target?.id) return;
    try {
      await workoutsApi.deleteSplit(target.id);
      setSplits((current) => current.filter((s) => s.id !== target.id));
    } catch (err: unknown) {
      alert(t('workout.deleteError') + getErrorMessage(err));
    }
  }

  const templates = Object.keys(SPLIT_TEMPLATES) as SplitTemplateKey[];

  return (
    <div className="animate-fade-in">
      <PageHeader
        title={t('workout.title')}
        subtitle={t('workout.subtitle')}
        actions={
          <Button variant="primary" onClick={() => setEditing({ title: '', notes: null, routines: [] })}>
            {t('workout.newSplitBtn')}
          </Button>
        }
      />

      <div className="stack mb-lg">
        <span className="text-sm text-secondary">{t('workout.templatesLabel')}</span>
        <div className="chip-scroller">
          {templates.map((key) => (
            <Chip key={key} variant="option" onClick={() => startFromTemplate(key)}>
              {t(`workout.templates.${key}`)}
            </Chip>
          ))}
        </div>
      </div>

      {loadError && (
        <div className="notice notice--danger mb-md" role="alert">{t('workout.loadError') + loadError}</div>
      )}

      {loading ? (
        <div className="skeleton w-full u-height-200" />
      ) : loadError ? null : splits.length === 0 ? (
        <div className="glass-card empty-state">
          <div className="empty-state-icon" aria-hidden="true">🏋️</div>
          <h3>{t('workout.emptyTitle')}</h3>
          <p className="text-secondary">{t('workout.emptyDesc')}</p>
        </div>
      ) : (
        <div className="stack stack--md">
          {splits.map((split, index) => (
            <div key={split.id} className="glass-card p-md stack" data-testid="split-card">
              <div className="list-row">
                <div className="list-row-main">
                  <h3 className="list-row-title">{split.title}</h3>
                  <div className="list-row-meta">
                    {t('workout.routineCount', { count: split.routines.length })}
                    {split.notes ? ` · ${split.notes}` : ''}
                  </div>
                </div>
                <div className="list-row-actions">
                  <Button variant="ghost" size="sm" className="btn-icon" onClick={() => handleMove(index, -1)} disabled={index === 0} aria-label={t('workout.moveUp')}>▲</Button>
                  <Button variant="ghost" size="sm" className="btn-icon" onClick={() => handleMove(index, 1)} disabled={index === splits.length - 1} aria-label={t('workout.moveDown')}>▼</Button>
                  <Button variant="secondary" size="sm" onClick={() => setEditing(split)}>{t('workout.edit')}</Button>
                  <Button variant="danger" size="sm" className="btn-icon" onClick={() => setDeleting(split)} aria-label={t('workout.delete')}>✕</Button>
                </div>
              </div>
              {split.routines.length > 0 && (
                <div className="stack stack--xs">
                  {split.routines.map((routine, i) => (
                    <div key={routine.id || i} className="list-row list-row--card">
                      <div className="list-row-main">
                        <div className="list-row-title">
                          <span className="tag">{i + 1}</span>
                          {routine.title}
                        </div>
                        <div className="list-row-meta">
                          {routine.exercises.length > 0
                            ? `${t('workout.exerciseCount', { count: routine.exercises.length })} · ${t('workout.setCount', { count: workingSetCount(routine) })} — ${routine.exercises.map((e) => e.name).join(', ')}`
                            : t('workout.noExercises')}
                        </div>
                      </div>
                    </div>
                  ))}
                </div>
              )}
            </div>
          ))}
        </div>
      )}

      <WorkoutSplitEditor initial={editing} saving={saving} onCancel={() => setEditing(null)} onSave={handleSave} />

      {deleting && (
        <ConfirmDialog
          title={t('workout.deleteTitle')}
          message={t('workout.deleteMsg', { title: deleting.title })}
          danger
          onConfirm={confirmDelete}
          onCancel={() => setDeleting(null)}
        />
      )}
    </div>
  );
}
