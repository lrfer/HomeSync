# 🛠️ Plano de Refatoração HomeSync — 2026-06-19

> Baseado na auditoria de **todos os projetos** (`backend/`, `frontend/`, `system-admin/`, `tools/`) feita em 2026-06-19.
> Cada item foi **verificado no código real** (file:line). Severidade: 🔴 crítico · 🟠 alto · 🟡 médio · ⚪ baixo/organização.
>
> Convenção de status: `[ ]` pendente · `[~]` em andamento · `[x]` concluído.

---

## Visão geral das fases

| Fase | Tema | Severidade | Esforço | Risco | Status |
|---|---|---|---|---|---|
| **R1** | Bugs reais + gate de type-check | 🔴 | Baixo | Baixo | ✅ 2026-06-19 |
| **R2** | Padronização backend (roles, fallback morto) | 🟠 | Baixo | Baixo | ✅ 2026-06-19 |
| **R3** | Quebra de god classes (AuthController) | 🟠 | Médio | Médio | ✅ 2026-06-19 |
| **R4** | Performance backend (N+1) | 🟡 | Baixo | Baixo | ✅ 2026-06-19 |
| **R5** | Type safety frontend (`any`, tsconfig) | 🟡 | Médio | Baixo | ✅ 2026-06-19 |
| **R6** | Primitivos de UI / inline styles | 🟡 | Alto | Médio | ⏳ fundamento 2026-06-19 |
| **R7** | Cobertura de testes de UI | 🟡 | Alto | Baixo | ✅ semeada 2026-06-19 |
| **R8** | Organização do repositório | ⚪ | Baixo | Baixo | ✅ 2026-06-19 |

Ordem recomendada: **R1 → R2 → R4 → R8** (quick wins) e depois **R3 → R5 → R6 → R7** (estruturais).

---

## 🔴 Fase R1 — Bugs reais e gate de type-check  ✅ CONCLUÍDA (2026-06-19)

> R1.1 resolvido com helper compartilhado `frontend/src/utils/mealTypes.ts` (usado por `DietDiary` e `WeeklyMealPlan`, removendo duplicação). R5.1 (tsconfig→ES2022) foi antecipado como pré-requisito do gate. Gate implementado via `tsconfig.build.json` (exclui testes) + `tsc -p tsconfig.build.json && vite build`. system-admin já tinha o gate (`tsc -b`). R1.3 também concluído.

### R1.1 · `entryTypeDisplay` indefinido (crash de runtime)
- **Arquivo:** `frontend/src/components/diet/DietDiary.tsx:184`
- **Problema:** `entryTypeDisplay(meal.mealType)` é chamado mas a função **não existe** em lugar nenhum. Quando há refeições planejadas para hoje (`todaysPlannedMeals.length > 0`), a tela quebra com `ReferenceError`. Sobra de um rename anterior.
- **Mudança:** introduzir um helper `mealTypeLabel(value)` (mesmo padrão já aplicado em `WeeklyMealPlan.tsx`) usando as chaves `planner.mealTypes.*` do namespace `diet`, e substituir a chamada.
- **Impacto:** corrige crash da aba Dieta; sem mudança de contrato. Reaproveita chaves i18n já criadas.

### R1.2 · Build não executa type-check
- **Arquivo:** `frontend/package.json` (`"build": "vite build"`)
- **Problema:** `vite build` (esbuild) **transpila sem checar tipos** → erros de tipo chegam à produção silenciosamente (foi assim que R1.1 escapou). Há um 2º erro latente em `frontend/src/services/api/core.ts:209` (`new Error(msg, { cause })` exige ES2022).
- **Mudança:** `"build": "tsc --noEmit && vite build"` e adicionar passo `tsc --noEmit` no CI. Mesmo tratamento no `system-admin/`.
- **Impacto:** quebra o build em erros de tipo (desejado). Exige R5.1 (subir `target` para ES2022) e correção dos erros atuais (`DietDiary`, `core.ts`) **antes** de ligar o gate, senão o build passa a falhar.

### R1.3 · Fallback morto em `ActiveProfileId`
- **Arquivo:** `backend/Services/Implementations/UserContext.cs:103-104`
- **Problema:** `Headers["X-Active-Profile-Id"].ToString() ?? Query["profileId"].ToString()` — `StringValues.ToString()` retorna `""`, nunca `null`; o `??` é código morto e o parâmetro `?profileId=` **nunca** é lido.
- **Mudança:** ler header e query explicitamente com checagem de `IsNullOrEmpty` em cascata.
- **Impacto:** restaura o fallback por query string (usado em SeedController/testes); sem efeito quando o header está presente.

---

## 🟠 Fase R2 — Padronização do backend  ✅ CONCLUÍDA (2026-06-19)

> R1.3 (fallback) já fora feito na R1. R2.1 concluído: adicionados `Roles.All`/`Roles.IsValid` e substituídos os literais em `User.cs`, `UpdateMemberRequest.cs`, `UserDto.cs`, `Program.cs`. O literal `"remove_member"` em `User.UpdatePrivileges` foi mantido (é uma *tab*, não role, e o nome da classe `AllowedTabs` colide com a propriedade homônima — tratar em cleanup à parte).

### R2.1 · Strings mágicas de Role
- **Arquivos:** `backend/Models/User.cs:36-42`, `backend/DTOs/Requests/UpdateMemberRequest.cs:13`, `backend/DTOs/Responses/UserDto.cs:38`, `backend/Program.cs:259`
- **Problema:** literais `"SystemAdmin"`/`"FamilyAdmin"`/`"Member"` espalhados, apesar de já existir `backend/Models/Constants.cs` (`Roles.*`).
- **Mudança:** trocar todos os literais por `Roles.SystemAdmin` etc. Avaliar `Roles.All` para o `if` de validação em `User.cs`.
- **Impacto:** ponto único de verdade; reduz risco de typo silencioso. Sem mudança de comportamento.

---

## 🟠 Fase R3 — Quebra do god controller `AuthController`  ✅ CONCLUÍDA (2026-06-19)

> `AuthController` (748→~240 linhas) reduzido ao núcleo (login, verify-totp, register, login-basic, google-login, refresh, logout). Criados `TwoFactorController`, `PasswordController`, `FamilyController`, `UsersController` — **todos com `[Route("api/v1/auth")]` explícito**, preservando as 26 rotas originais (verificado: nenhum template duplicado). Helper `GetRequiredUserId` extraído para `UserContextExtensions`. Testes atualizados (família agora via `FamilyController`). Build 0 warn, suite verde.

- **Arquivo:** `backend/Controllers/AuthController.cs` (**748 linhas**)
- **Problema:** responsabilidades demais — login, 2FA/TOTP, refresh token, grupos de família, reset de senha.
- **Mudança:** dividir por contexto, mantendo a delegação a CQRS:
  - `AuthController` (login, refresh, logout)
  - `TwoFactorController` (setup/verify/disable TOTP)
  - `PasswordResetController` (forgot/reset)
  - `FamilyController` (create/join/members/roles)
- **Impacto:** arquivos menores e coesos; **rotas mudam de prefixo** → alinhar com `frontend/src/services/api/*` e `system-admin`. Mitigar mantendo as mesmas rotas (`[Route("auth/...")]`) mesmo em controllers separados, evitando breaking change no cliente.

---

## 🟡 Fase R4 — Performance no backend (N+1)  ✅ CONCLUÍDA (2026-06-19)

> Adicionada `GetRecipesByIdsQuery` (filtra por perfil ativo, 1 consulta `IN`) e o loop em `MealPlanQueries` passou a montar um dicionário antes de iterar. Eliminado o `await` por entry.

- **Arquivo:** `backend/Features/MealPlan/MealPlanQueries.cs:80-95`
- **Problema:** para cada `entry` do plano, uma query individual `GetRecipeByIdQuery` (N+1).
- **Mudança:** criar `GetRecipesByIdsQuery(IEnumerable<string> ids)` e montar um dicionário antes do loop.
- **Impacto:** 1 query no lugar de N (≤21). Ganho modesto hoje, elimina o anti-pattern e escala melhor. Risco baixo.

---

## 🟡 Fase R5 — Type safety no frontend

### R5.1 · `tsconfig` desatualizado
- **Arquivo:** `frontend/tsconfig.json:3,5` (`target`/`lib` = ES2020)
- **Mudança:** subir para `ES2022` (Capacitor/WebView modernos suportam). Resolve o erro de `Error cause` e habilita R1.2.
- **Impacto:** nenhuma regressão esperada em Android/Chrome atuais; revalidar build do APK.

### R5.2 · Excesso de `any`/`as any`  ✅
- **Feito:** removidos os `styles.X as any` (já redundantes — `styles` é `Record<string, React.CSSProperties>`) em `CookingMode`, `CookingTimerControls`, `CookingModeCarousel` (30 casts); e os casts de dados redundantes onde o tipo já tinha o campo (`recipe.category/prepTime`, `log.*Goal`) em `RecipeDetailPage`, `DietMacroRings`, `DietDiary`, `HomePage` (~14). `as any` caiu de ~77 → 33.
- **Deixado de propósito:** `(ing as any).estimatedCost/substitutes` e `(info as any).macrosPer100g` — campos não declarados nos DTOs cujo contrato com o backend não pude verificar; e `prefillValues: any` (precisa de um tipo de formulário). Tratar quando o contrato for confirmado.

---

## 🟡 Fase R6 — Primitivos de UI / fim dos inline styles  ⏳ FUNDAMENTO (2026-06-19)

- **Feito:** criado o primitivo `Stack` (`components/ui/Stack.tsx`, exportado em `ui/index.ts`) que encapsula o padrão `style={{ display:'flex', flexDirection, gap, alignItems, justifyContent }}` repassando estilos extras via `style` (saída byte-idêntica). Migrado `CoShoppersBadge` como referência. typecheck/lint/99 testes verdes.
- **⚠️ Cuidado crítico na migração:** `display:flex` puro é `flex-direction: row` por padrão no CSS, mas `Stack` tem default `direction='column'`. **Sempre** passar `direction="row"` ao converter um flex sem `flexDirection` explícito, senão o layout vira coluna.
- **Pendente (incremental, exige QA visual):** os ~600 inline styles restantes em ~30 arquivos (`DashboardPage` 61, `RecipeDetailPage` 48, `WeeklyMealPlan` 42…). Migrar por módulo usando `Card`/`Stack` + as classes utilitárias já existentes (`flex`, `gap-sm`…), com revisão visual no app — **não** automatizável às cegas.
- **Por que parou aqui:** sem rodar o app não há como validar regressão visual; converter em massa às cegas é arriscado. Fundamento + referência entregues; o resto segue por módulo com olho humano.

---

## 🟡 Fase R7 — Cobertura de testes de UI  ✅ SEMEADA (2026-06-19)

- **Feito:** primeiro componente/render testado, estabelecendo o padrão de mocks (i18n via `t`=chave, `services/api`, `SnackbarContext`, filhos pesados como `DietMacroRings`/recharts):
  - `utils/__tests__/mealTypes.test.ts` — funções puras `mealTypeLabel`/`mealTypeOptions`.
  - `components/diet/__tests__/DietDiary.test.tsx` — **regressão direta do R1.1**: renderiza refeições planejadas sem o `ReferenceError` de `entryTypeDisplay`.
  - Suíte frontend: 7 → **9 suites, 99 testes**.
- **Continuação (Iteração 11):** ampliar para `ShoppingChecklist`, `RecipeForm`, `WeeklyMealPlan`, `Layout` (controle de acesso) usando o mesmo padrão.

---

## ⚪ Fase R8 — Organização do repositório  ✅ CONCLUÍDA (2026-06-19)

- **`tools/`:** HTMLs movidos para `tools/dev/` + `tools/README.md` explicando que são one-off de design (fora do build/CI). ✅
- **Docs históricos:** `analysis_code_smells.md`, `PLANO_DE_TESTES.md`, `task.md` movidos para `docs/` (via `git mv`, preserva histórico). ✅
- **Decisão (desvio do plano original):** `README.md`, `COMO_EXECUTAR.md` e o **plano ativo** (`PLANO_DE_REFATORACAO_2026-06-19.md`) **permanecem na raiz** — README é convenção, COMO_EXECUTAR é citado no setup, e o plano é referenciado pela memória/contexto e está em atualização contínua.
- **README:** árvore de arquivos e seção "Contribuindo" atualizadas (removidas referências ao `PLANO_CODE_SMELLS.md` já deletado).
- **Impacto:** raiz mais limpa; sem efeito em build/runtime.

---

## ✅ Pontos positivos confirmados (não mexer)

- Backend: CQRS limpo, **Unit of Work** implementado, **sem** sync-over-async, `UtcNow` consistente, **sem** `catch` vazio, `X-User-Id`/`X-User-Role` já restritos a `IsDevelopment()`, 365 testes.
- Frontend: camada de API **modularizada** (`services/api/*`), `X-User-Id` removido do cliente, offline sync (IndexedDB), SignalR, i18n pt-BR/en completo, lint **zerado**.
- system-admin: `authFetch` com refresh de token + fila de retentativas bem implementado.

---

## Dependências entre fases

```
R1.2 (gate tsc) ── depende de ── R1.1 + R5.1 + correção de core.ts
R3 (split controller) ── coordenar com ── frontend/system-admin (rotas)
R6/R7 ── independentes, podem correr em paralelo
```
