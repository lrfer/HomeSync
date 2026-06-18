import { calcRecipeMacros } from '../macroCalculator';

const makeIngredient = (quantity: number, cals: number, carbs: number, proteins: number, fats: number) => ({
  quantity,
  macrosPer100: { calories: cals, carbs, proteins, fats },
});

describe('calcRecipeMacros', () => {
  it('retorna zeros para lista vazia', () => {
    const result = calcRecipeMacros([]);
    expect(result).toEqual({ calories: 0, carbs: 0, protein: 0, fat: 0 });
  });

  it('calcula macros para 1 porção simples', () => {
    const ingredients = [makeIngredient(100, 200, 10, 20, 5)];
    const result = calcRecipeMacros(ingredients, 1, 1);
    expect(result.calories).toBe(200);
    expect(result.carbs).toBe(10);
    expect(result.protein).toBe(20);
    expect(result.fat).toBe(5);
  });

  it('escala por quantidade do ingrediente (200g de 100g/base)', () => {
    const ingredients = [makeIngredient(200, 100, 10, 20, 5)];
    const result = calcRecipeMacros(ingredients, 1, 1);
    expect(result.calories).toBe(200);
    expect(result.carbs).toBe(20);
    expect(result.protein).toBe(40);
    expect(result.fat).toBe(10);
  });

  it('divide por número de porções da receita', () => {
    const ingredients = [makeIngredient(100, 400, 20, 40, 10)];
    const result = calcRecipeMacros(ingredients, 4, 1);
    expect(result.calories).toBe(100);
    expect(result.carbs).toBe(5);
    expect(result.protein).toBe(10);
    expect(result.fat).toBe(3);
  });

  it('multiplica pelas porções solicitadas', () => {
    const ingredients = [makeIngredient(100, 200, 20, 10, 5)];
    const result = calcRecipeMacros(ingredients, 1, 2);
    expect(result.calories).toBe(400);
    expect(result.carbs).toBe(40);
    expect(result.protein).toBe(20);
    expect(result.fat).toBe(10);
  });

  it('soma múltiplos ingredientes', () => {
    const ingredients = [
      makeIngredient(100, 100, 10, 10, 5),
      makeIngredient(50, 200, 20, 20, 10),
    ];
    const result = calcRecipeMacros(ingredients, 1, 1);
    expect(result.calories).toBe(200);  // 100 + 100
    expect(result.carbs).toBe(20);      // 10 + 10
    expect(result.protein).toBe(20);    // 10 + 10
    expect(result.fat).toBe(10);        // 5 + 5
  });

  it('ignora ingrediente sem macrosPer100', () => {
    const ingredients = [
      { quantity: 100 },
      makeIngredient(100, 200, 10, 20, 5),
    ];
    const result = calcRecipeMacros(ingredients as any, 1, 1);
    expect(result.calories).toBe(200);
  });

  it('trata quantity undefined como 0', () => {
    const ingredients = [{ macrosPer100: { calories: 500, carbs: 50, proteins: 50, fats: 20 } }];
    const result = calcRecipeMacros(ingredients as any, 1, 1);
    expect(result.calories).toBe(0);
  });

  it('usa defaults (recipeServings=1, requestedServings=1)', () => {
    const ingredients = [makeIngredient(100, 300, 30, 25, 10)];
    const result = calcRecipeMacros(ingredients);
    expect(result.calories).toBe(300);
  });

  it('arredonda valores calculados', () => {
    const ingredients = [makeIngredient(100, 101, 10.4, 20.6, 5.3)];
    const result = calcRecipeMacros(ingredients, 3, 1);
    expect(result.calories).toBe(34);   // 101/3 ≈ 33.67 → 34
    expect(result.carbs).toBe(3);       // 10.4/3 ≈ 3.47 → 3
    expect(result.protein).toBe(7);     // 20.6/3 ≈ 6.87 → 7
  });

  it('protege contra recipeServings=0 (evita divisão por zero)', () => {
    const ingredients = [makeIngredient(100, 200, 10, 20, 5)];
    const result = calcRecipeMacros(ingredients, 0, 1);
    expect(result.calories).toBe(200); // servingFactor = 1/(0||1) = 1
  });

  it('trata propriedades de macros parcialmente ausentes como 0', () => {
    const ingredients = [{ quantity: 100, macrosPer100: { calories: 200 } }];
    const result = calcRecipeMacros(ingredients as any, 1, 1);
    expect(result.calories).toBe(200);
    expect(result.carbs).toBe(0);
    expect(result.protein).toBe(0);
    expect(result.fat).toBe(0);
  });

  it('trata todos os macros ausentes (macrosPer100 = {}) como 0', () => {
    const ingredients = [{ quantity: 100, macrosPer100: {} }];
    const result = calcRecipeMacros(ingredients as any, 1, 1);
    expect(result).toEqual({ calories: 0, carbs: 0, protein: 0, fat: 0 });
  });

  it('aceita ingredients undefined (usa [] via ||)', () => {
    const result = calcRecipeMacros(undefined as any, 1, 1);
    expect(result).toEqual({ calories: 0, carbs: 0, protein: 0, fat: 0 });
  });
});
