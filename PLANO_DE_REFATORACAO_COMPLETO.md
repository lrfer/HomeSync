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

## 🟡 Fase I — Desmembramento do Frontend (God Components) [Em andamento]
**Problema:** Componentes React estão com muitas responsabilidades, lidando com lógica de negócios, chamadas de API, UI e efeitos complexos.

**✅ Concluído:**
- `services/api/` separado por domínio (`authApi`, `shoppingApi`, `pantryApi`, `recipesApi`, `dietApi`, `mealPlanApi`) — feito antes desta fase
- Hooks extraídos: `useShoppingList`, `useRecipeTimer`, `useVoiceDictation`, `useWakeLock`, `useOfflineList`, `useRecipeForm` (novo), `useDashboardData` (novo)
- `RecipeFormPage.tsx`: 358 → 269 linhas (13 estados + 3 loaders movidos para `useRecipeForm`)
- `DashboardPage.tsx`: 340 → 277 linhas (5 fetches paralelos movidos para `useDashboardData`)
- Bugfix: import path errado em `WeeklyMealPlan.tsx` (`../../../i18n/format` → `../../i18n/format`)

**🔜 Pendente:**
- `ShoppingModeOverlay.tsx` (316 linhas) — candidato a extração de hook
- `FamilySettingsSection.tsx` (310 linhas) — candidato a sub-componentes
- `CookingMode.tsx` (333 linhas) — `useSpeechCommands` e `useSwipeGesture` ainda inline

### Fase J — Purificação do Backend (CQRS Avançado)
**Problema:** Ainda temos controllers e handlers gordinhos e com múltiplas intenções.
**Ação:**
1. Arquivos gigantes como `AuthCommands.cs` e `ShoppingCommands.cs` continuarão sendo desmembrados em classes/arquivos unitários de 1 Comando / 1 Handler.
2. Limpeza total do `AuthController` removendo qualquer lógica de persistência que ainda não esteja atrás do MediatR.
3. Checagem de isolamento de DTOs: Garantir que não estamos expondo Entidades puras do Entity Framework para os Controllers, evitando referências circulares.

### Fase K — Padronização, Anti-Patterns e Lint Estrito
**Ação Final de Polimento:**
1. Identificação final e quebra de qualquer arquivo com mais de 300 linhas de código (*Bad Smells*).
2. Remoção de todos os "Any" (`any`) não justificados do TypeScript no Frontend.
3. Varredura final arquitetural de Injeção de Dependências no C# (evitar instanciamento indevido, otimização de `Scoped` vs `Singleton`).
4. Estabilização final de todos os testes unitários da aplicação pós-quebra de código.
