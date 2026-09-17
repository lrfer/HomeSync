/**
 * Data no formato yyyy-mm-dd usando o fuso LOCAL. `toISOString().split('T')[0]` converte para
 * UTC antes de cortar — no Brasil, às 22h isso vira o dia seguinte e o relatório "de hoje"
 * pulava um dia.
 */
export function toLocalDateString(date: Date = new Date()): string {
  const y = date.getFullYear();
  const m = String(date.getMonth() + 1).padStart(2, '0');
  const d = String(date.getDate()).padStart(2, '0');
  return `${y}-${m}-${d}`;
}

/** Primeiro dia do mês corrente, em yyyy-mm-dd local. */
export function startOfMonthString(date: Date = new Date()): string {
  return toLocalDateString(new Date(date.getFullYear(), date.getMonth(), 1));
}

/** Domingo da semana que contém a data, em yyyy-mm-dd local. */
export function startOfWeekString(date: Date = new Date()): string {
  const d = new Date(date.getFullYear(), date.getMonth(), date.getDate());
  d.setDate(d.getDate() - d.getDay());
  return toLocalDateString(d);
}

/** Interpreta "yyyy-mm-dd" como data LOCAL (new Date("yyyy-mm-dd") interpreta como UTC). */
export function parseLocalDate(value: string): Date {
  const [y, m, d] = value.split('-').map(Number);
  return new Date(y, (m || 1) - 1, d || 1);
}
