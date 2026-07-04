/**
 * Extrai uma mensagem legível de um valor `unknown` capturado em `catch`.
 * Evita `catch (err: any)` (bypass de type-safety) — R13-F2.
 */
export function getErrorMessage(err: unknown, fallback = ''): string {
  if (err instanceof Error) return err.message || fallback;
  if (typeof err === 'string') return err || fallback;
  if (err && typeof err === 'object' && 'message' in err) {
    const message = (err as { message?: unknown }).message;
    if (typeof message === 'string') return message || fallback;
  }
  return fallback;
}
