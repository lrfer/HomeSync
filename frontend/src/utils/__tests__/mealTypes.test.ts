import { MEAL_TYPE_VALUES, mealTypeOptions, mealTypeLabel } from '../mealTypes';

// t fake: ecoa a chave (suficiente para verificar o mapeamento valor -> chave)
const t = (key: string) => key;

describe('mealTypes', () => {
  it('expõe os quatro valores de domínio em pt-BR', () => {
    expect(MEAL_TYPE_VALUES).toEqual(['Café da Manhã', 'Almoço', 'Lanche', 'Jantar']);
  });

  describe('mealTypeOptions', () => {
    it('gera uma opção por valor, preservando o value persistido', () => {
      const options = mealTypeOptions(t);
      expect(options).toHaveLength(4);
      expect(options.map(o => o.value)).toEqual(['Café da Manhã', 'Almoço', 'Lanche', 'Jantar']);
    });

    it('traduz cada rótulo pela chave correta do namespace diet', () => {
      const options = mealTypeOptions(t);
      expect(options[0].label).toBe('planner.mealTypes.breakfast');
      expect(options[1].label).toBe('planner.mealTypes.lunch');
      expect(options[2].label).toBe('planner.mealTypes.snack');
      expect(options[3].label).toBe('planner.mealTypes.dinner');
    });
  });

  describe('mealTypeLabel', () => {
    it('mapeia um valor conhecido para a chave de tradução', () => {
      expect(mealTypeLabel('Almoço', t)).toBe('planner.mealTypes.lunch');
      expect(mealTypeLabel('Jantar', t)).toBe('planner.mealTypes.dinner');
    });

    it('faz fallback para o próprio valor quando desconhecido', () => {
      // Regressão do bug entryTypeDisplay (R1.1): valores fora do mapa não quebram.
      expect(mealTypeLabel('Brunch', t)).toBe('Brunch');
      expect(mealTypeLabel('', t)).toBe('');
    });
  });
});
