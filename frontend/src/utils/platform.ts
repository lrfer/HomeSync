/**
 * Utilitários para detecção de plataforma (Capacitor / nativo vs. web).
 *
 * Centraliza as verificações de `(window as any).Capacitor` que estavam
 * duplicadas em ~13 locais do projeto, eliminando o cast `as any` espalhado.
 */

/** Retorna `true` quando o app está rodando dentro do Capacitor (Android/iOS). */
export const isCapacitor = (): boolean =>
  !!(window as any).Capacitor;

/**
 * Retorna `true` quando o app está rodando como app nativo (Capacitor instalado
 * e a plataforma não é 'web', ou seja, é Android ou iOS).
 */
export const isNative = (): boolean => {
  const platform = (window as any).Capacitor?.getPlatform?.();
  return platform === 'ios' || platform === 'android';
};

/** Retorna o nome da plataforma atual: 'android', 'ios' ou 'web'. */
export const getPlatform = (): 'android' | 'ios' | 'web' =>
  (window as any).Capacitor?.getPlatform?.() ?? 'web';
