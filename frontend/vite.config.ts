import { defineConfig, loadEnv } from 'vite'
import react from '@vitejs/plugin-react'

// https://vite.dev/config/
export default defineConfig(({ mode }) => {
  // Carrega o .env do modo e também o .env base para não perder a URL do ngrok no build de produção
  const env = loadEnv(mode, process.cwd(), '')
  const defaultEnv = loadEnv('', process.cwd(), '')
  const apiBaseUrl = process.env.VITE_API_BASE_URL || env.VITE_API_BASE_URL || defaultEnv.VITE_API_BASE_URL || ''

  return {
    plugins: [react()],
    define: {
      'process.env.VITE_API_BASE_URL': JSON.stringify(apiBaseUrl),
      'import.meta.env.VITE_API_BASE_URL': JSON.stringify(apiBaseUrl),
      // Lido por services/api/core.ts (getApiBase) — evita import.meta, que o Jest não suporta.
      'globalThis.__HOMESYNC_API_BASE__': JSON.stringify(apiBaseUrl),
    },
  }
})
