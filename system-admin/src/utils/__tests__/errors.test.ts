import { describe, test, expect } from 'vitest';
import { getErrorMessage } from '../errors';

describe('getErrorMessage (R18-F2)', () => {
  test('extrai a mensagem de um Error', () => {
    expect(getErrorMessage(new Error('falhou'))).toBe('falhou');
  });

  test('aceita string crua', () => {
    expect(getErrorMessage('texto solto')).toBe('texto solto');
  });

  test('lê a propriedade message de um objeto qualquer', () => {
    expect(getErrorMessage({ message: 'via objeto' })).toBe('via objeto');
  });

  test('cai no fallback para valores sem mensagem útil', () => {
    expect(getErrorMessage(null, 'padrão')).toBe('padrão');
    expect(getErrorMessage({}, 'padrão')).toBe('padrão');
    expect(getErrorMessage(new Error(''), 'padrão')).toBe('padrão');
    expect(getErrorMessage(42, 'padrão')).toBe('padrão');
  });
});
