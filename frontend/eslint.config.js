import js from '@eslint/js'
import globals from 'globals'
import reactHooks from 'eslint-plugin-react-hooks'
import reactRefresh from 'eslint-plugin-react-refresh'
import tseslint from 'typescript-eslint'
import { defineConfig, globalIgnores } from 'eslint/config'

import i18nextPlugin from 'eslint-plugin-i18next'

export default defineConfig([
  globalIgnores(['dist', 'android/**', 'ios/**', 'coverage/**', '**/*.test.ts', '**/*.test.tsx']),
  {
    files: ['**/*.{ts,tsx}'],
    languageOptions: {
      parser: tseslint.parser,
      globals: {
        ...globals.browser,
        ...globals.jest,
      },
      parserOptions: { ecmaFeatures: { jsx: true } },
    },
    plugins: {
      '@typescript-eslint': tseslint.plugin,
      'i18next': i18nextPlugin,
      'react-hooks': reactHooks,
      'react-refresh': reactRefresh
    },
    rules: {
      // 1. Regras Recomendadas Base
      ...js.configs.recommended.rules,
      ...tseslint.configs.recommended.rules,
      ...reactHooks.configs.recommended.rules,

      // 2. React Hooks (Essencial para evitar bugs no React)
      'react-hooks/rules-of-hooks': 'error',
      'react-hooks/exhaustive-deps': 'warn',
      'react-hooks/set-state-in-effect': 'off',

      // 3. React Refresh (Boas práticas para Vite)
      'react-refresh/only-export-components': [
        'warn',
        { allowConstantExport: true },
      ],

      // 4. Regras de TypeScript
      'no-undef': 'off', // Correto deixar off: O próprio TypeScript já faz essa checagem de forma melhor.

      // Substituímos o no-unused-vars nativo pela versão do TypeScript
      'no-unused-vars': 'off',
      '@typescript-eslint/no-unused-vars': [
        'warn',
        { argsIgnorePattern: '^_' } // Permite variáveis não usadas se começarem com "_" (ex: _event)
      ],

      // Impede usar uma variável antes de ser criada, mas com suporte ao TS
      'no-use-before-define': 'off',
      '@typescript-eslint/no-use-before-define': 'error',

      // 5. Boas Práticas Gerais
      'no-empty': 'warn', // Avisa sobre blocos de código vazios esquecidos

      // 6. Internacionalização (i18n)
      'i18next/no-literal-string': ['warn', { 
        markupOnly: true, 
        ignoreTextWords: ['✕', '✓', 'g', 'ml', 'kg', 'un', 'col. sopa', 'xícara', '🍞', '🥩', '🥑', '🛒', 'Também em:', 'Português (Brasil)', 'English', '...', '0', '1', '2', '3', '4', '5', '6', '7', '8', '9'],
        ignoreAttribute: ['className', 'style', 'type', 'id', 'name', 'variant', 'size']
      }]
    }
  },
])