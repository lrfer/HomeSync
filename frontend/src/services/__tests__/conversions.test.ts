import { getConversionHelpers, getKnownIngredients, conversions } from '../conversions';

describe('getConversionHelpers', () => {
  it('retorna item correto em busca exata', () => {
    const result = getConversionHelpers('leite');
    expect(result).not.toBeNull();
    expect(result!.baseUnit).toBe('ml');
  });

  it('normaliza para minúsculas', () => {
    const result = getConversionHelpers('AÇÚCAR');
    expect(result).not.toBeNull();
    expect(result!.baseUnit).toBe('g');
  });

  it('ignora espaços extras com trim', () => {
    const result = getConversionHelpers('  sal  ');
    expect(result).not.toBeNull();
    expect(result!.baseUnit).toBe('g');
  });

  it('busca parcial — nome contém a chave', () => {
    const result = getConversionHelpers('farinha de trigo branca');
    expect(result).not.toBeNull();
    expect(result!.baseUnit).toBe('g');
  });

  it('busca parcial — chave contém o nome', () => {
    const result = getConversionHelpers('manteig');
    expect(result).not.toBeNull();
    expect(result!.baseUnit).toBe('g');
  });

  it('retorna null para ingrediente desconhecido', () => {
    expect(getConversionHelpers('xyz_desconhecido_abc')).toBeNull();
  });

  it('retorna null para string vazia', () => {
    expect(getConversionHelpers('')).toBeNull();
  });

  it('retorna helpers corretos para leite condensado', () => {
    const result = getConversionHelpers('leite condensado');
    expect(result).not.toBeNull();
    expect(result!.helpers).toHaveLength(2);
    expect(result!.helpers[0].value).toBe(395);
    expect(result!.helpers[1].value).toBe(198);
  });

  it('retorna helpers corretos para ovo', () => {
    const result = getConversionHelpers('ovo');
    expect(result).not.toBeNull();
    expect(result!.baseUnit).toBe('unidade');
    expect(result!.helpers.find(h => h.label === '1 dúzia')?.value).toBe(12);
    expect(result!.helpers.find(h => h.label === '½ dúzia')?.value).toBe(6);
  });

  it('retorna helpers para whey protein', () => {
    const result = getConversionHelpers('whey protein');
    expect(result).not.toBeNull();
    expect(result!.helpers.find(h => h.label === '1 scoop (30g)')?.value).toBe(30);
  });

  it('retorna helpers para água', () => {
    const result = getConversionHelpers('água');
    expect(result).not.toBeNull();
    expect(result!.baseUnit).toBe('ml');
    expect(result!.helpers.find(h => h.label === '1 litro')?.value).toBe(1000);
  });
});

describe('getKnownIngredients', () => {
  it('retorna array de strings não vazio', () => {
    const ingredients = getKnownIngredients();
    expect(Array.isArray(ingredients)).toBe(true);
    expect(ingredients.length).toBeGreaterThan(0);
  });

  it('contém os ingredientes principais', () => {
    const ingredients = getKnownIngredients();
    expect(ingredients).toContain('açúcar');
    expect(ingredients).toContain('leite');
    expect(ingredients).toContain('ovo');
    expect(ingredients).toContain('sal');
    expect(ingredients).toContain('manteiga');
  });

  it('retorna exatamente as chaves do objeto conversions', () => {
    expect(getKnownIngredients()).toEqual(Object.keys(conversions));
  });
});
