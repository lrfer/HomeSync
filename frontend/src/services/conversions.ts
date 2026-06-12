export interface ConversionHelper {
  label: string;
  value: number;
}

export interface ConversionItem {
  baseUnit: string;
  helpers: ConversionHelper[];
}

export const conversions: Record<string, ConversionItem> = {
  'leite condensado': {
    baseUnit: 'g',
    helpers: [
      { label: '1 lata/caixa', value: 395 },
      { label: '½ lata', value: 198 },
    ],
  },
  'creme de leite': {
    baseUnit: 'g',
    helpers: [
      { label: '1 caixinha', value: 200 },
      { label: '½ caixinha', value: 100 },
    ],
  },
  'manteiga': {
    baseUnit: 'g',
    helpers: [
      { label: '1 colher de sopa', value: 15 },
      { label: '1 tablete (200g)', value: 200 },
      { label: '½ tablete', value: 100 },
    ],
  },
  'açúcar': {
    baseUnit: 'g',
    helpers: [
      { label: '1 xícara', value: 200 },
      { label: '½ xícara', value: 100 },
      { label: '1 colher de sopa', value: 12 },
    ],
  },
  'farinha de trigo': {
    baseUnit: 'g',
    helpers: [
      { label: '1 xícara', value: 120 },
      { label: '½ xícara', value: 60 },
      { label: '1 colher de sopa', value: 8 },
    ],
  },
  'leite': {
    baseUnit: 'ml',
    helpers: [
      { label: '1 xícara', value: 240 },
      { label: '½ xícara', value: 120 },
      { label: '1 copo', value: 200 },
      { label: '1 litro', value: 1000 },
    ],
  },
  'água': {
    baseUnit: 'ml',
    helpers: [
      { label: '1 xícara', value: 240 },
      { label: '1 copo', value: 200 },
      { label: '1 litro', value: 1000 },
    ],
  },
  'ovo': {
    baseUnit: 'unidade',
    helpers: [
      { label: '1 unidade', value: 1 },
      { label: '½ dúzia', value: 6 },
      { label: '1 dúzia', value: 12 },
    ],
  },
  'óleo': {
    baseUnit: 'ml',
    helpers: [
      { label: '1 colher de sopa', value: 15 },
      { label: '½ xícara', value: 120 },
      { label: '1 xícara', value: 240 },
    ],
  },
  'chocolate em pó': {
    baseUnit: 'g',
    helpers: [
      { label: '1 colher de sopa', value: 7 },
      { label: '½ xícara', value: 40 },
      { label: '1 xícara', value: 80 },
    ],
  },
  'fermento em pó': {
    baseUnit: 'g',
    helpers: [
      { label: '1 colher de chá', value: 4 },
      { label: '1 colher de sopa', value: 12 },
    ],
  },
  'sal': {
    baseUnit: 'g',
    helpers: [
      { label: '1 pitada', value: 0.5 },
      { label: '1 colher de chá', value: 6 },
      { label: '1 colher de sopa', value: 18 },
    ],
  },
  'whey protein': {
    baseUnit: 'g',
    helpers: [
      { label: '1 scoop (30g)', value: 30 },
      { label: '2 scoops', value: 60 },
    ],
  },
  'aveia': {
    baseUnit: 'g',
    helpers: [
      { label: '1 colher de sopa', value: 10 },
      { label: '½ xícara', value: 40 },
      { label: '1 xícara', value: 80 },
    ],
  },
  'arroz': {
    baseUnit: 'g',
    helpers: [
      { label: '1 xícara', value: 180 },
      { label: '½ xícara', value: 90 },
    ],
  },
  'feijão': {
    baseUnit: 'g',
    helpers: [
      { label: '1 xícara', value: 170 },
      { label: '½ xícara', value: 85 },
    ],
  },
  'adoçante': {
    baseUnit: 'ml',
    helpers: [
      { label: '5 gotas', value: 0.5 },
      { label: '10 gotas', value: 1 },
      { label: '1 colher de chá', value: 5 },
    ],
  },
};

export function getConversionHelpers(ingredientName: string): ConversionItem | null {
  if (!ingredientName) return null;
  const normalized = ingredientName.toLowerCase().trim();

  // Busca exata
  if (conversions[normalized]) return conversions[normalized];

  // Busca parcial
  for (const [key, value] of Object.entries(conversions)) {
    if (normalized.includes(key) || key.includes(normalized)) {
      return value;
    }
  }

  return null;
}

export function getKnownIngredients(): string[] {
  return Object.keys(conversions);
}

export default conversions;
