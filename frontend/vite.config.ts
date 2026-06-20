import { defineConfig, loadEnv } from 'vite'
import react from '@vitejs/plugin-react'

// https://vite.dev/config/
export default defineConfig(({ mode }) => {
  // Carrega o .env (sem prefixo obrigatório) para embutir a URL da API no bundle.
  const env = loadEnv(mode, process.cwd(), '')
  return {
    plugins: [react()],
    define: {
      // getApiBase() lê `process.env.VITE_API_BASE_URL`. O Vite não expõe isso por
      // padrão (só `import.meta.env`), então injetamos aqui para o valor do .env ser
      // realmente embutido no bundle — essencial para o build mobile apontar ao ngrok.
      'process.env.VITE_API_BASE_URL': JSON.stringify(env.VITE_API_BASE_URL || ''),
    },
  }
})
