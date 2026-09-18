// Service worker de DESATIVAÇÃO — não remova este arquivo ainda.
//
// O PWA foi desativado em 2026-09-17: o mobile é o app Capacitor. Mas quem abriu o app pelo
// túnel antes disso tem o service worker antigo instalado, e ele servia o index.html DO CACHE
// (estratégia network-first com fallback). Apagar só o registro no index.html não chega a esses
// clientes: o JS novo nunca carrega para mandar desregistrar.
//
// O navegador sempre busca /sw.js da rede para checar atualização (ignora o cache HTTP por até
// 24h). Quando encontra esta versão, ela se instala, apaga todos os caches, se desregistra e
// recarrega as abas abertas — que então vêm da rede, sem service worker.
//
// Pode ser removido quando não houver mais nenhum cliente com a versão antiga (algumas semanas).

self.addEventListener('install', () => {
  self.skipWaiting();
});

self.addEventListener('activate', (event) => {
  event.waitUntil((async () => {
    const keys = await caches.keys();
    await Promise.all(keys.map((key) => caches.delete(key)));
    await self.registration.unregister();
    const clients = await self.clients.matchAll({ type: 'window' });
    for (const client of clients) {
      client.navigate(client.url);
    }
  })());
});
