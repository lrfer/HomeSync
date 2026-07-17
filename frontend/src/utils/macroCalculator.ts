import { matchPantryItem } from './pantryMatcher';
import { PantryItem, MacrosDto } from '../types';

// =====================================================================
// Tipos
// =====================================================================

export interface MacroTotals {
  calories: number;
  carbs: number;
  protein: number;
  fat: number;
}

// R21-F8: forma estrutural mínima de um ingrediente para cálculo de macros (antes `any[]`).
export interface MacroSource {
  name?: string;
  quantity?: number;
  unit?: string;
  macrosPer100?: (MacrosDto & { protein?: number; fat?: number }) | null;
  macros?: (MacrosDto & { protein?: number; fat?: number }) | null;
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
 * @param pantryItems Opcional: lista de itens da dispensa para busca de macros substitutos.
 */
export function calcRecipeMacros(
  ingredients: MacroSource[],
  recipeServings: number = 1,
  requestedServings: number = 1,
  pantryItems?: PantryItem[]
): MacroTotals {
  const totalForWholeRecipe = (ingredients || []).reduce(
    (acc, ing) => {
      let m = ing.macrosPer100 || ing.macros;
      if (!m || (m.calories === 0 && m.carbs === 0 && m.proteins === 0 && m.fats === 0)) {
        if (pantryItems) {
          const matchPantry = matchPantryItem(ing.name || '', pantryItems);
          if (matchPantry?.macrosPer100) {
            m = matchPantry.macrosPer100;
          }
        }
      }

      if (!m) return acc;

      // Ingredientes são registrados por 100g/ml ou por unidade inteira
      const isCountBased = ing.unit && ing.unit !== 'g' && ing.unit !== 'ml';
      const factor = isCountBased ? (ing.quantity ?? 0) : ((ing.quantity ?? 0) / 100);
      acc.calories += (m.calories  ?? 0) * factor;
      acc.carbs    += (m.carbs     ?? 0) * factor;
      acc.protein  += (m.proteins ?? m.protein ?? 0) * factor;
      acc.fat      += (m.fats ?? m.fat ?? 0) * factor;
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
