import type { RoutineExercise, WorkoutRoutine, WorkoutSet, WorkoutSetType, WorkoutSplit } from '../types';
import { parseDecimal } from './number';

/** Mesmo vocabulário fechado do backend (Models/WorkoutSplit.cs → MuscleGroups.All). */
export const MUSCLE_GROUPS = [
  'chest', 'upper_back', 'lats', 'lower_back', 'traps', 'shoulders', 'biceps', 'triceps',
  'forearms', 'abdominals', 'quadriceps', 'hamstrings', 'glutes', 'calves', 'abductors',
  'adductors', 'neck', 'cardio', 'full_body', 'other',
] as const;

export const SET_TYPES: WorkoutSetType[] = ['normal', 'warmup', 'dropset', 'failure'];

/** Modelos de divisão: só a estrutura de dias, os exercícios ficam por conta de quem treina. */
export const SPLIT_TEMPLATES = {
  fullBody: ['fullBody'],
  upperLower: ['upper', 'lower'],
  ppl: ['push', 'pull', 'legs'],
  abc: ['a', 'b', 'c'],
  abcde: ['a', 'b', 'c', 'd', 'e'],
} as const;

export type SplitTemplateKey = keyof typeof SPLIT_TEMPLATES;

/**
 * Lê o campo de repetições: "10" → reps fixas; "8-12" (ou "8–12", "8 a 12") → faixa.
 * Vazio → sem alvo. Retorna null quando o texto não é válido.
 */
export function parseReps(text: string): Pick<WorkoutSet, 'reps' | 'repRangeStart' | 'repRangeEnd'> | null {
  const value = text.trim();
  if (!value) return { reps: null, repRangeStart: null, repRangeEnd: null };
  const range = value.match(/^(\d{1,4})\s*(?:-|–|a|to)\s*(\d{1,4})$/i);
  if (range) {
    const start = Number(range[1]);
    const end = Number(range[2]);
    if (start > end) return null;
    if (start === end) return { reps: start, repRangeStart: null, repRangeEnd: null };
    return { reps: null, repRangeStart: start, repRangeEnd: end };
  }
  if (/^\d{1,4}$/.test(value)) return { reps: Number(value), repRangeStart: null, repRangeEnd: null };
  return null;
}

export function formatReps(set: WorkoutSet): string {
  if (set.repRangeStart != null && set.repRangeEnd != null) return `${set.repRangeStart}-${set.repRangeEnd}`;
  return set.reps != null ? String(set.reps) : '';
}

/** Carga em kg aceitando vírgula; vazio → null (peso do corpo / não definido). */
export function parseWeight(text: string): number | null {
  if (!text.trim()) return null;
  const value = parseDecimal(text);
  return value != null && value >= 0 ? value : null;
}

/** Move um item uma posição para cima (-1) ou para baixo (+1). Fora dos limites → mesma lista. */
export function moveItem<T>(list: T[], index: number, delta: -1 | 1): T[] {
  const target = index + delta;
  if (index < 0 || index >= list.length || target < 0 || target >= list.length) return list;
  const next = [...list];
  [next[index], next[target]] = [next[target], next[index]];
  return next;
}

export function newSet(previous?: WorkoutSet): WorkoutSet {
  // Copia o alvo da série anterior: é como as pessoas montam 3x10, 4x8-12 etc.
  return previous
    ? { ...previous, type: previous.type === 'warmup' ? 'normal' : previous.type }
    : { type: 'normal', reps: 10, repRangeStart: null, repRangeEnd: null, weightKg: null };
}

export function newExercise(): RoutineExercise {
  return { name: '', muscleGroup: 'other', restSeconds: 90, notes: null, supersetId: null, sets: [newSet(), newSet(), newSet()] };
}

export function newRoutine(title = ''): WorkoutRoutine {
  return { id: null, title, notes: null, exercises: [] };
}

/** Cria o rascunho de uma divisão a partir de um modelo, com os nomes de dia já traduzidos. */
export function splitFromTemplate(
  key: SplitTemplateKey,
  title: string,
  dayTitle: (day: string) => string,
): WorkoutSplit {
  return { title, notes: null, routines: SPLIT_TEMPLATES[key].map((day) => newRoutine(dayTitle(day))) };
}

/** Total de séries "de trabalho" (sem aquecimento) da rotina — o que o Hevy mostra como volume. */
export function workingSetCount(routine: WorkoutRoutine): number {
  return routine.exercises.reduce(
    (acc, ex) => acc + ex.sets.filter((s) => s.type !== 'warmup').length,
    0,
  );
}

/** Problemas que o servidor recusaria, checados antes de salvar. Retorna chaves de i18n. */
export function validateSplit(split: WorkoutSplit): string[] {
  const errors: string[] = [];
  if (!split.title.trim()) errors.push('workout.errors.titleRequired');
  if (split.routines.some((r) => !r.title.trim())) errors.push('workout.errors.routineTitleRequired');
  if (split.routines.some((r) => r.exercises.some((e) => !e.name.trim()))) {
    errors.push('workout.errors.exerciseNameRequired');
  }
  return errors;
}
