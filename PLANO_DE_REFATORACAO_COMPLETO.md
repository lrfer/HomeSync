# Plano de Refatoração Geral (HomeSync)

Este documento centraliza todas as fases da nossa grande refatoração de arquitetura, abrangendo o que já foi entregue e o que está por vir para o Frontend e Backend.

---

## ✅ Fases Concluídas (A a H)
Focaram em resolver problemas críticos de concorrência, performance, padrão visual e internacionalização.

- **Fase A — Unit of Work:** Implementação do padrão UoW no Entity Framework para garantir que transações do banco (salvar múltiplos itens) sejam atômicas. Remoção dos `SaveChangesAsync` espalhados nos repositórios.
- **Fase B — Finalização de Compras:** Otimização da finalização de listas de compras. Antes o frontend fazia N chamadas para o backend; agora faz apenas 1 request transacional (`FinishShoppingListCommand`).
- **Fase C — Primitivos de UI:** Criação de componentes base no Frontend (`Button`, `Card`, `Chip`, `Modal`) para remover centralizar estilos e remover `style={{}}` inline espalhados.
- **Fase D — Nomenclatura & Limpeza DB:** Padronização das tabelas de nutrição do banco SQLite para o Inglês, uso correto do `ILogger` e limpezas no DbContext.
- **Fase E — Domain Events:** Desacoplamento das regras de negócio usando eventos de domínio. Atualização do histórico de compras agora escuta o evento `ShoppingItemCheckedEvent`.
- **Fase F — Limpezas Menores:** Limpeza de parâmetros não utilizados nas rotas e consolidação do CSS base.

---

## ✅ Fase G — Internacionalização (i18next) [Concluída]
- **O que foi feito:** Configuração base do `i18next`, criação dos arquivos de tradução `pt-BR` e `en` separados por domínios (shopping, pantry, diet, etc), troca da UI hardcoded por hooks `useTranslation` e adição do seletor de idiomas nas configurações.
- **Commit:** `c4ebcb9`

---

## ✅ Fase H — Estratégia de Erros e Exceções do Backend [Concluída]
- **O que foi feito:** Backend retorna códigos de erro padronizados (`error.recipe.notFound`, `error.auth.invalidCredentials`); frontend faz o map e traduz nativamente via `i18next`.
- **Commit:** `c4ebcb9` (junto com G)

---

## ✅ Fase I — Desmembramento do Frontend (God Components) [Concluída]
**Commit:** `44e512c`

- `CookingMode.tsx`: 333 → ~200 linhas — `useSwipeGesture` e `useSpeechCommands` extraídos
- `ShoppingModeOverlay.tsx`: 316 → ~265 linhas — `useShoppingOverlay` hook + `ShoppingDrawer` sub-componente
- `FamilySettingsSection.tsx`: 310 → 38 linhas — split em `FamilyGroupDrawer` e `MembersDrawer`
- Hooks totais: `useShoppingList`, `useRecipeTimer`, `useVoiceDictation`, `useWakeLock`, `useOfflineList`, `useRecipeForm`, `useDashboardData`, `useSwipeGesture`, `useSpeechCommands`, `useShoppingOverlay`

---

## ✅ Fase J — Purificação do Backend (CQRS Avançado) [Concluída]
**Commit:** `44e512c`

- `ShoppingCommands.cs` desmembrado em 6 arquivos individuais em `Features/Shopping/Commands/`
- `AuthController`: removidas dependências `_refreshTokenRepo` e `_unitOfWork` (eram 8 → 6 args)
- Novos commands: `RevokeRefreshTokenCommand`, `RotateRefreshTokenCommand`
- `DeleteUserAccountCommand`: inclui revogação de refresh tokens
- `UnauthorizedException` adicionada a `CustomExceptions.cs`
- 428 testes passando (eram 365)

---

## ✅ Fase K — Padronização, Anti-Patterns e Lint Estrito [Concluída]
**Commit:** `44e512c`

- `styles: any` → `Record<string, React.CSSProperties>` em `CookingModeCarousel` e `CookingTimerControls`
- `familyLogs: any[]` → `FamilyAuditLog[]` (novo tipo adicionado a `responses.ts`)
- `meal: any` / `getDayMacros(dayEntries: any[])` → `MealPlanEntry` em `WeeklyMealPlan` e `DietDiary`
- `MealPlanEntryDto.recipeId: string` → `string?` (corrige erro pré-existente)
- DI auditada: `MediatorBus` como Singleton é seguro pois cria sub-escopos; `IUnitOfWork` e handlers como Scoped corretos
