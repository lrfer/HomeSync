import * as fs from 'fs';
import * as path from 'path';

/**
 * Guarda de regressão para a CSP do nginx (`script-src 'self'`).
 *
 * R23-S1: o index.html tinha um <script> inline (registro do service worker). A CSP o bloqueava
 * em produção, em silêncio — nos testes e no dev server nada aparecia, porque nenhum dos dois passa
 * pelo nginx. Qualquer script inline que volte aqui quebra do mesmo jeito.
 */
describe('index.html', () => {
  // Comentários saem antes da varredura: não executam, e o próprio index.html cita "<script>"
  // num comentário explicando esta regra.
  const html = fs.readFileSync(path.resolve(__dirname, '../../index.html'), 'utf8')
    .replace(/<!--[\s\S]*?-->/g, '');

  it('não tem <script> inline (a CSP do nginx é script-src \'self\')', () => {
    const scripts = html.match(/<script\b[^>]*>[\s\S]*?<\/script>/gi) ?? [];
    const inline = scripts.filter(tag => {
      const open = tag.match(/<script\b[^>]*>/i)![0];
      const body = tag.slice(open.length, -'</script>'.length).trim();
      return !/\bsrc\s*=/.test(open) || body.length > 0;
    });
    expect(inline).toEqual([]);
  });

  it('não tem handlers de evento inline (onload=, onclick=...), também bloqueados pela CSP', () => {
    expect(html).not.toMatch(/\son[a-z]+\s*=/i);
  });

  it('não registra service worker nem manifest (PWA desativado; o mobile é o Capacitor)', () => {
    expect(html).not.toMatch(/serviceWorker\.register/);
    expect(html).not.toMatch(/rel=["']manifest["']/);
  });
});
