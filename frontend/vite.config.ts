import { defineConfig, loadEnv } from 'vite'
import react from '@vitejs/plugin-react'

// https://vite.dev/config/
export default defineConfig(({ mode }) => {
  // Carrega o .env do modo e também o .env base (build de produção/APK lê VITE_API_BASE_URL daí).
  const env = loadEnv(mode, process.cwd(), '')
  const defaultEnv = loadEnv('', process.cwd(), '')
  const pick = (key: string) => process.env[key] || env[key] || defaultEnv[key] || ''

  const apiBaseUrl = pick('VITE_API_BASE_URL')
  // Client ID Web do Google (público). Vazio = botão "Entrar com Google" desabilitado.
  const googleClientId = pick('VITE_GOOGLE_CLIENT_ID')

  // Para onde o dev server encaminha /api. O backend do docker-compose publica a 5000 só em
  // 127.0.0.1 — quem está de fora (celular, túnel) nunca fala com ele direto, só através daqui.
  const devApiTarget = pick('VITE_DEV_API_TARGET') || 'http://localhost:5000'

  // Hosts extras além dos túneis conhecidos, separados por vírgula (ex.: meupc.local).
  const extraHosts = pick('VITE_DEV_ALLOWED_HOSTS').split(',').map(h => h.trim()).filter(Boolean)

  return {
    plugins: [react()],
    server: {
      // 0.0.0.0: acessível pela LAN e por túnel apontado para esta porta.
      host: true,
      port: 5173,

      // R23-E1: o Vite 6 recusa requisições cujo Host não conhece (proteção contra DNS
      // rebinding). IPs e localhost passam sozinhos; os domínios dos túneis precisam estar aqui.
      // O ponto na frente libera qualquer subdomínio.
      allowedHosts: ['.ts.net', '.ngrok-free.app', '.ngrok.app', '.trycloudflare.com', ...extraHosts],

      // R23-E1: UMA porta só para o mundo externo. O dev server encaminha a API (e o WebSocket
      // do SignalR) para o backend local, então testar de outra rede significa expor só a 5173 —
      // o backend fica em 127.0.0.1 e ninguém de fora forja X-Forwarded-For contra ele.
      // Mesma origem também elimina CORS no desenvolvimento.
      proxy: {
        '/api': {
          target: devApiTarget,
          changeOrigin: true,
          ws: true,
          // Repassa o IP real do cliente (X-Forwarded-For) — o backend confia na rede do Docker,
          // então o rate limit e o lockout enxergam o celular, não o dev server.
          xfwd: true,
        },
      },

      // Atrás de túnel HTTPS (Tailscale/ngrok/cloudflared) o HMR precisa sair pela 443 do túnel,
      // não pela 5173. Só ligue se o recarregamento automático não funcionar pelo túnel.
      hmr: pick('VITE_HMR_CLIENT_PORT') ? { clientPort: Number(pick('VITE_HMR_CLIENT_PORT')) } : undefined,
    },
    define: {
      'process.env.VITE_API_BASE_URL': JSON.stringify(apiBaseUrl),
      'import.meta.env.VITE_API_BASE_URL': JSON.stringify(apiBaseUrl),
      // Lido por services/api/core.ts (getApiBase) — evita import.meta, que o Jest não suporta.
      'globalThis.__HOMESYNC_API_BASE__': JSON.stringify(apiBaseUrl),
      'globalThis.__HOMESYNC_GOOGLE_CLIENT_ID__': JSON.stringify(googleClientId),
    },
  }
})
