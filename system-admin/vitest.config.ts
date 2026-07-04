import { defineConfig } from 'vitest/config'
import react from '@vitejs/plugin-react'

// Configuração dedicada de testes (R18-QA1). Mantida separada de vite.config.ts
// para não arrastar tipos de teste ao build de produção (`tsc -b`).
export default defineConfig({
  plugins: [react()],
  test: {
    globals: true,
    environment: 'happy-dom',
    setupFiles: './src/test/setup.ts',
    include: ['src/**/*.test.{ts,tsx}'],
  },
})
