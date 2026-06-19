# Fase G: Internacionalização (i18next)

- `[x]` **Setup Base**
  - `[x]` Instalar `i18next`, `react-i18next`, `i18next-browser-languagedetector`, `@capacitor/device`, `eslint-plugin-i18next` no `frontend`.
  - `[x]` Criar e configurar `frontend/src/i18n/index.ts`.
  - `[x]` Criar e configurar `frontend/src/i18n/format.ts` (funções com `Intl`).
  - `[x]` Adicionar `import './i18n'` no `main.tsx`.
  - `[x]` Configurar `eslint-plugin-i18next` como `warn`.
- `[x]` **Migração: Componentes Comuns (`common`)**
  - `[x]` Criar `pt-BR/common.json` e `en/common.json`.
  - `[x]` Aplicar em `Modal.tsx`, `Layout.tsx`, e afins.
- `[x]` **Migração: Shopping**
  - `[x]` Criar `pt-BR/shopping.json` e `en/shopping.json`.
  - `[x]` Aplicar em `ShoppingListPage.tsx`, `ShoppingChecklist.tsx`, etc.
- `[x]` **Migração: Pantry**
  - `[x]` Criar `pt-BR/pantry.json` e `en/pantry.json`.
  - `[x]` Aplicar nos arquivos do Pantry.
- `[x]` **Migração: Diet**
  - `[x]` Criar `pt-BR/diet.json` e `en/diet.json`.
  - `[x]` Aplicar nos arquivos do Diet.
- `[x]` **Migração: Recipes**
  - `[x]` Criar `pt-BR/recipes.json` e `en/recipes.json`.
  - `[x]` Aplicar nos arquivos de Recipes.
- `[x]` **Migração: Settings & Seletor de Idioma**
  - `[x]` Criar `pt-BR/settings.json` e `en/settings.json`.
  - `[x]` Implementar Seletor de Idioma no `SettingsPage.tsx` e salvar em Preferences.
  - `[x]` Aplicar nos arquivos do Settings.
- `[x]` **Migração: Dashboard**
  - `[x]` Criar `pt-BR/dashboard.json` e `en/dashboard.json`.
  - `[x]` Aplicar nos arquivos do Dashboard.
- `[x]` **Migração: Auth**
  - `[x]` Criar `pt-BR/auth.json` e `en/auth.json`.
  - `[x]` Aplicar nos arquivos de Autenticação (`AuthCard.tsx`).
- `[x]` **Correção final de Warnings ESLint**
  - `[x]` Arrumar os alertas do `eslint-plugin-i18next` que sobrarem.

## Fase H: Estratégia de Erros do Backend
- `[x]` **Backend: Padronização**
  - `[x]` Localizar exceções que retornam texto pt-BR ao usuário.
  - `[x]` Substituir por códigos de erro (ex: `error.recipeNotFound`).
- `[x]` **Frontend: Tradução**
  - `[x]` Adicionar chaves de erro nos arquivos `pt-BR` e `en` (`common.json` ou similar).
  - `[x]` Ajustar capturas de erro (ex: em `api.ts`, ou em `try/catch` no front) para traduzir o código retornado.

## Fase I: Desmembramento do Frontend (God Components)
- `[x]` **Refatorar ShoppingListPage / ShoppingChecklist**
  - `[x]` Criar Custom Hook `useShoppingList` para abstrair as chamadas de API, filtros e estado offline.
  - `[x]` Subdividir `ShoppingChecklist` em componentes menores (ex: `ShoppingItemRow`, `ShoppingCategoryGroup`).
- `[x]` **Refatorar CookingMode**
  - `[x]` Extrair `useRecipeTimer`.
  - `[x]` Separar os sub-componentes (Step Carousel vs Timer Controls).
- `[x]` **Modularizar api.ts**
  - `[x]` Criar diretório `services/api/` e separar por domínios (`shoppingApi.ts`, `recipesApi.ts`, etc).
  - `[x]` Isolar a lógica de interceptação offline em um módulo próprio.

## Fase J: Purificação do Backend (CQRS e Handlers)
- `[x]` **Purificar AuthController**
  - `[x]` Extrair lógica de `RemoveFromFamily` e deleção de usuário para Comandos fechados e atômicos.
- `[x]` **Quebrar AuthCommands.cs**
  - `[x]` Dividir `AuthCommands.cs` em arquivos individuais (`LoginCommand.cs`, `RegisterCommand.cs`, etc).
  - `[x]` (Opcional) Separar estratégias do `GeminiService.cs`.

## Fase K: Varredura Arquitetural, Anti-patterns e God Components
- `[ ]` **Correção de Lint Warnings no Frontend**
  - `[ ]` Resolver 232 problemas apontados pelo Eslint (`no-unused-vars`, `no-empty`, `i18next/no-literal-string`, etc).
- `[ ]` **Backend: Códigos de Erro Constantes**
  - `[ ]` Trocar mensagens em português nos Controllers/Handlers por códigos de erro estáveis (ex: `error.recipe.notFound`).
  - `[ ]` Garantir logs apropriados e retorno padronizado para BadRequest e Forbidden.
- `[ ]` **Frontend: Quebra de God Components**
  - `[ ]` `App.tsx` (Extrair Providers e Routes)
  - `[ ]` `ShoppingListPage.tsx` & `ShoppingChecklist.tsx` (Custom Hooks e sub-componentes)
  - `[ ]` `RecipeFormPage.tsx` (Separar seções do form)
  - `[ ]` `DashboardPage.tsx` (Extrair widgets)
- `[ ]` **Backend: Anti-patterns e Bad Smells**
  - `[ ]` Revisar Injeção de Dependência (evitar `new` indevido).
  - `[ ]` Revisar Isolamento de Domínio (usar DTOs invés de entidades).
