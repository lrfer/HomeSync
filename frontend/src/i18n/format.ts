import i18next from 'i18next';

export function formatCurrency(value: number): string {
  const lng = i18next.language || 'pt-BR';
  return new Intl.NumberFormat(lng, {
    style: 'currency',
    currency: lng === 'en' ? 'USD' : 'BRL',
  }).format(value);
}

export function formatDate(date: Date | string | number): string {
  const lng = i18next.language || 'pt-BR';
  const d = new Date(date);
  return new Intl.DateTimeFormat(lng, {
    dateStyle: 'short',
    timeStyle: 'short',
  }).format(d);
}
