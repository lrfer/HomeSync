import {
  formatReps, moveItem, newSet, parseReps, parseWeight, splitFromTemplate, validateSplit, workingSetCount,
} from '../workoutSplit';
import type { WorkoutRoutine } from '../../types';

describe('parseReps', () => {
  it('lê repetições fixas', () => {
    expect(parseReps('10')).toEqual({ reps: 10, repRangeStart: null, repRangeEnd: null });
  });

  it.each(['8-12', '8 - 12', '8–12', '8 a 12', '8 to 12'])('lê a faixa "%s"', (text) => {
    expect(parseReps(text)).toEqual({ reps: null, repRangeStart: 8, repRangeEnd: 12 });
  });

  it('faixa com início igual ao fim vira repetição fixa', () => {
    expect(parseReps('10-10')).toEqual({ reps: 10, repRangeStart: null, repRangeEnd: null });
  });

  it('vazio limpa o alvo', () => {
    expect(parseReps('  ')).toEqual({ reps: null, repRangeStart: null, repRangeEnd: null });
  });

  it.each(['12-8', 'dez', '8-', '-5', '1.5'])('recusa "%s"', (text) => {
    expect(parseReps(text)).toBeNull();
  });
});

describe('formatReps', () => {
  it('ida e volta com parseReps', () => {
    expect(formatReps({ type: 'normal', repRangeStart: 8, repRangeEnd: 12 })).toBe('8-12');
    expect(formatReps({ type: 'normal', reps: 5 })).toBe('5');
    expect(formatReps({ type: 'normal' })).toBe('');
  });
});

describe('parseWeight', () => {
  it('aceita vírgula e ponto', () => {
    expect(parseWeight('22,5')).toBe(22.5);
    expect(parseWeight('22.5')).toBe(22.5);
  });

  it('vazio ou negativo vira null', () => {
    expect(parseWeight('')).toBeNull();
    expect(parseWeight('-10')).toBeNull();
  });
});

describe('moveItem', () => {
  it('troca com o vizinho', () => {
    expect(moveItem(['a', 'b', 'c'], 0, 1)).toEqual(['b', 'a', 'c']);
    expect(moveItem(['a', 'b', 'c'], 2, -1)).toEqual(['a', 'c', 'b']);
  });

  it('fora dos limites devolve a MESMA lista (o chamador usa isso para não fazer nada)', () => {
    const list = ['a', 'b'];
    expect(moveItem(list, 0, -1)).toBe(list);
    expect(moveItem(list, 1, 1)).toBe(list);
  });
});

describe('newSet', () => {
  it('copia o alvo da série anterior, mas aquecimento vira série normal', () => {
    const next = newSet({ type: 'warmup', reps: 12, weightKg: 20 });
    expect(next).toMatchObject({ type: 'normal', reps: 12, weightKg: 20 });
  });
});

describe('splitFromTemplate', () => {
  it('cria os dias do modelo na ordem, com nomes traduzidos e sem id', () => {
    const split = splitFromTemplate('ppl', 'PPL', (day) => `dia:${day}`);
    expect(split.title).toBe('PPL');
    expect(split.routines.map((r) => r.title)).toEqual(['dia:push', 'dia:pull', 'dia:legs']);
    expect(split.routines.every((r) => r.id == null && r.exercises.length === 0)).toBe(true);
  });
});

describe('workingSetCount', () => {
  it('não conta aquecimento', () => {
    const routine: WorkoutRoutine = {
      title: 'Push',
      exercises: [
        { name: 'Supino', muscleGroup: 'chest', sets: [{ type: 'warmup' }, { type: 'normal' }, { type: 'failure' }] },
        { name: 'Desenvolvimento', muscleGroup: 'shoulders', sets: [{ type: 'dropset' }] },
      ],
    };
    expect(workingSetCount(routine)).toBe(3);
  });
});

describe('validateSplit', () => {
  it('aponta nome da divisão, do dia e do exercício faltando', () => {
    expect(validateSplit({
      title: ' ',
      routines: [{ title: '', exercises: [{ name: '', muscleGroup: 'other', sets: [] }] }],
    })).toEqual([
      'workout.errors.titleRequired',
      'workout.errors.routineTitleRequired',
      'workout.errors.exerciseNameRequired',
    ]);
  });

  it('divisão completa passa', () => {
    expect(validateSplit({ title: 'ABC', routines: [{ title: 'A', exercises: [] }] })).toEqual([]);
  });
});
