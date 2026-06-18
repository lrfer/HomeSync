/**
 * Utilitários para cálculo de macronutrientes por receita.
 *
 * Centraliza a lógica que estava copy-pastada em 3 locais da DietPage,
 * com variações sutis nos nomes dos campos (protein/proteins, fat/fats).
 */

// =====================================================================
// Tipos
// =====================================================================

/** Ingrediente com campos macros opcionais (compatível com tipos legacy). */
interface IngredientWithMacros {
  quantity?: number;
  macros?: RawMacros;
  macrosPer100?: RawMacros;
}

/** Campos de macros aceitos pela API (variações de nomenclatura). */
interface RawMacros {
  calories?: number;
  carbs?: number;
  proteins?: number;
  protein?: number;
  fats?: number;
  fat?: number;
}

/** Resultado normalizado de um cálculo de macros. */
export interface MacroTotals {
  calories: number;
  carbs: number;
  /** Alias normalizado — sempre use `protein` no output. */
  protein: number;
  /** Alias normalizado — sempre use `fat` no output. */
  fat: number;
}

// =====================================================================
// Funções
// =====================================================================

/**
 * Calcula os macros totais de uma receita para um número de porções dado.
 *
 * Suporta os dois esquemas de nomenclatura do backend:
 * - `proteins` / `fats` (schema novo)
 * - `protein` / `fat`  (schema legacy de compatibilidade)
 *
 * @param ingredients Lista de ingredientes da receita.
 * @param recipeServings Total de porções que a receita rende (default 1).
 * @param requestedServings Porções que o usuário vai consumir (default 1).
 */
export function calcRecipeMacros(
  ingredients: IngredientWithMacros[],
  recipeServings: number = 1,
  requestedServings: number = 1
): MacroTotals {
  const totalForWholeRecipe = (ingredients || []).reduce(
    (acc, ing) => {
      // Aceita tanto `macros` quanto `macrosPer100` (campos de compatibilidade)
      const m: RawMacros | undefined = ing.macros ?? ing.macrosPer100;
      if (!m) return acc;

      // Ingredientes são registrados por 100g — fator de escala pela quantidade real
      const scaleFactor = (ing.quantity ?? 0) / 100;
      acc.calories += (m.calories ?? 0) * scaleFactor;
      acc.carbs    += (m.carbs    ?? 0) * scaleFactor;
      // Normaliza protein/proteins → protein
      acc.protein  += ((m.proteins ?? m.protein) ?? 0) * scaleFactor;
      // Normaliza fat/fats → fat
      acc.fat      += ((m.fats    ?? m.fat)      ?? 0) * scaleFactor;
      return acc;
    },
    { calories: 0, carbs: 0, protein: 0, fat: 0 } as MacroTotals
  );

  // Divide pelo número de porções da receita e multiplica pelas porções pedidas
  const servingFactor = requestedServings / (recipeServings || 1);
  return {
    calories: Math.round(totalForWholeRecipe.calories * servingFactor),
    carbs:    Math.round(totalForWholeRecipe.carbs    * servingFactor),
    protein:  Math.round(totalForWholeRecipe.protein  * servingFactor),
    fat:      Math.round(totalForWholeRecipe.fat      * servingFactor),
  };
}
