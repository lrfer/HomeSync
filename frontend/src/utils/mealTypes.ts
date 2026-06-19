/**
 * Tipos de refeição do planejamento semanal / diário.
 *
 * O `value` é o valor de domínio **persistido** (mantido em pt-BR para não
 * quebrar dados já gravados e comparações no backend); apenas o rótulo exibido
 * é traduzido via i18n (`diet:planner.mealTypes.*`).
 */

type TranslateFn = (key: string) => string;

export const MEAL_TYPE_VALUES = ['Café da Manhã', 'Almoço', 'Lanche', 'Jantar'] as const;

const KEY_BY_VALUE: Record<string, string> = {
  'Café da Manhã': 'planner.mealTypes.breakfast',
  'Almoço': 'planner.mealTypes.lunch',
  'Lanche': 'planner.mealTypes.snack',
  'Jantar': 'planner.mealTypes.dinner',
};

/** Opções `{ value, label }` para popular um `<select>` de tipo de refeição. */
export function mealTypeOptions(t: TranslateFn): { value: string; label: string }[] {
  return MEAL_TYPE_VALUES.map(value => ({ value, label: t(KEY_BY_VALUE[value]) }));
}

/** Rótulo traduzido de um valor de tipo de refeição persistido (fallback: o próprio valor). */
export function mealTypeLabel(value: string, t: TranslateFn): string {
  const key = KEY_BY_VALUE[value];
  return key ? t(key) : value;
}
