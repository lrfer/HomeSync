# HomeSync — Frontend

Aplicativo de gerenciamento doméstico. Construído com React + Vite + TypeScript e empacotado como APK Android via Capacitor.

## Stack

- **React 19** + **Vite 6** + **TypeScript**
- **Capacitor 8** — compilação Android/iOS nativa
- **React Router 7** — navegação SPA
- **SignalR** — sincronização em tempo real com o backend
- **recharts** — gráficos de gastos mensais
- **Offline-first** — IndexedDB (sync queue) + cache local para Dispensa, Lista e Receitas

## Módulos

| Rota | Página | Descrição |
|---|---|---|
| `/` | `HomePage` | Login / onboarding |
| `/pantry` | `PantryPage` | Dispensa com OCR de cupom fiscal |
| `/shopping` | `ShoppingListPage` | Lista de compras + histórico |
| `/diet` | `DietPage` | Diário de dieta + plano semanal |
| `/recipes` | `RecipeDetailPage` / `RecipeFormPage` | Receitas com modo cozinha |
| `/dashboard` | `DashboardPage` | Gráficos de gastos |
| `/settings` | `SettingsPage` | Conta, família, privacidade |

## Scripts

```bash
npm run dev          # servidor de desenvolvimento
npm run build        # build de produção
npm run lint         # ESLint
npm run test         # testes unitários (Jest)
npm run test:watch   # testes em modo watch
npm run test:coverage # testes + relatório de cobertura
```

## Testes

Configurados com **Jest 29** + **React Testing Library** + **ts-jest**.

```
frontend/
├── jest.config.js        # ESM export default; ts-jest; jsdom; threshold 70%
├── jest.setup.ts         # @testing-library/jest-dom; localStorage mock; fetch mock
├── tsconfig.test.json    # module: CommonJS para ts-jest (diferente do tsconfig de build)
└── src/
    ├── services/__tests__/
    │   ├── conversions.test.ts   # getConversionHelpers, getKnownIngredients
    │   └── logger.test.ts        # sendLog, syncOfflineLogs, setupGlobalErrorHandlers
    ├── utils/__tests__/
    │   ├── macroCalculator.test.ts # calcRecipeMacros (porções, escala, macros nulos)
    │   ├── platform.test.ts        # isCapacitor, isNative, getPlatform
    │   └── showMessage.test.ts     # keywords de erro / sucesso / info
    └── context/__tests__/
        ├── AuthContext.test.tsx    # login, logout, setCurrentUser, setActiveProfile
        └── SnackbarContext.test.tsx # show/close/auto-dismiss por tipo
```

**Cobertura atual:** 96.7% statements · 86.4% branches · 100% functions · 97% lines

### Nota de compatibilidade

O `package.json` usa `"type": "module"`, então `jest.config.js` usa `export default {}` (ESM). O `tsconfig.test.json` sobrescreve `module: CommonJS` e `moduleResolution: node` para o ts-jest funcionar em modo CJS. Módulos que usam `import.meta.env` (como `api.ts`) são mockados via `jest.mock()` com factory nos testes que dependem deles.

## Variáveis de ambiente

| Variável | Descrição | Padrão |
|---|---|---|
| `VITE_API_BASE_URL` | URL base da API (obrigatório em builds Capacitor) | `/api/v1` |

Crie um `.env.local` na raiz de `frontend/` para desenvolvimento local:

```
VITE_API_BASE_URL=http://localhost:5000/api/v1
```

## Build Android

```bash
npm run build
npx cap sync android
npx cap open android   # abre no Android Studio
```
