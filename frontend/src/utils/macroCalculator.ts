// =====================================================================
// Tipos
// =====================================================================

interface IngredientWithMacros {
  quantity?: number;
  macrosPer100?: RawMacros;
}

interface RawMacros {
  calories?: number;
  carbs?: number;
  proteins?: number;
  fats?: number;
}

export interface MacroTotals {
  calories: number;
  carbs: number;
  protein: number;
  fat: number;
}

// =====================================================================
// Funções
// =====================================================================

/**
 * Calcula os macros totais de uma receita para um número de porções dado.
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
      const m: RawMacros | undefined = ing.macrosPer100;
      if (!m) return acc;

      // Ingredientes são registrados por 100g — fator de escala pela quantidade real
      const scaleFactor = (ing.quantity ?? 0) / 100;
      acc.calories += (m.calories  ?? 0) * scaleFactor;
      acc.carbs    += (m.carbs     ?? 0) * scaleFactor;
      acc.protein  += (m.proteins  ?? 0) * scaleFactor;
      acc.fat      += (m.fats      ?? 0) * scaleFactor;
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
