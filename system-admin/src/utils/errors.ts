/**
 * Extrai uma mensagem legível de um valor `unknown` capturado em `catch`.
 * Evita o uso de `catch (err: any)` (bypass de type-safety) — R18-F2.
 */
export function getErrorMessage(err: unknown, fallback = 'Erro inesperado.'): string {
  if (err instanceof Error) return err.message || fallback;
  if (typeof err === 'string') return err || fallback;
  if (err && typeof err === 'object' && 'message' in err) {
    const message = (err as { message?: unknown }).message;
    if (typeof message === 'string' && message) return message;
  }
  return fallback;
}
