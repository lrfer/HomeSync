/**
 * Converte o texto de um campo numérico em número, aceitando vírgula OU ponto como separador
 * decimal ("5,50", "5.50", "1 250,00"). Retorna null quando vazio ou inválido.
 */
export function parseDecimal(value: string | number | null | undefined): number | null {
  if (value === null || value === undefined) return null;
  if (typeof value === 'number') return Number.isFinite(value) ? value : null;
  const cleaned = value.trim().replace(/\s/g, '');
  if (!cleaned) return null;
  // "1.250,50" → remove pontos de milhar quando há vírgula decimal.
  const normalized = cleaned.includes(',')
    ? cleaned.replace(/\./g, '').replace(',', '.')
    : cleaned;
  const n = parseFloat(normalized);
  return Number.isFinite(n) ? n : null;
}

/** Lê a preferência de separador decimal salva nas Preferências. */
export function decimalSeparator(): ',' | '.' {
  try {
    return localStorage.getItem('numberFormat') === 'dot' ? '.' : ',';
  } catch {
    return ',';
  }
}

/** Formata um número para exibir dentro de um campo de texto respeitando a preferência. */
export function formatDecimalInput(value: number | null | undefined, digits?: number): string {
  if (value === null || value === undefined || !Number.isFinite(value)) return '';
  const str = digits !== undefined ? value.toFixed(digits) : String(value);
  return decimalSeparator() === ',' ? str.replace('.', ',') : str;
}
