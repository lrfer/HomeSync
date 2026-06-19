# Plano de Melhorias — Comitê de Engenharia Multi-Agente

> Origem: auditoria do "Comitê de Engenharia Multi-Agente" em 2026-06-19 sobre o ecossistema completo (frontend mobile/web, system-admin, backend .NET, banco).
> Convenção: cada passo é independente e commitável (`fix:`/`refactor:` + push ao concluir). Marcar `[x]` ao finalizar.

---

## ✅ Fase S — Segurança (CONCLUÍDA 2026-06-19)

### Passo S1: Forçar HTTPS metadata em produção ✅
- [x] `options.RequireHttpsMetadata = !isDevelopment` em [`DependencyInjectionExtensions.cs`](backend/Architecture/DependencyInjectionExtensions.cs)

### Passo S2: Cifrar `TwoFactorSecret` em repouso ✅
- [x] `ITotpSecretProtector` + `TotpSecretProtector` (ASP.NET Data Protection, propósito `HomeSync.TwoFactorSecret.v1`)
- [x] Chaves persistidas em `/app/dp-keys` via volume Docker `dp-keys`
- [x] `ConfirmTwoFactorCommandHandler` chama `Protect` antes de gravar
- [x] `VerifyTotpCommandHandler` chama `Unprotect`; exceção → retorna `null` (acesso negado)
- [x] Migração one-time idempotente em `Program.cs` (detecta texto claro, re-cifra na inicialização)
- [x] 9 novos testes em `TwoFactorCommandHandlerTests.cs` — 416/416 passando

### Passo S3: Hardening de superfície ✅
- [x] Seção "⚠️ Notas de segurança" em `COMO_EXECUTAR.md` (risco de `ASPNETCORE_ENVIRONMENT=Development` exposto, chaves DP, JWT_SECRET)

---

## ✅ Fase G — Arquitetura Backend (C#) — CONCLUÍDA (manual 2026-06-19)

### Passo G1: Tirar regra de negócio do `AuthController.Register` ✅
- [x] `CreateUserCommand` recebe primitivos `(Email, Name, PasswordHash, FamilyId)`; Role/`AllowedTabs` decididos no handler ([`CreateUserCommand.cs`](backend/Features/Auth/Commands/CreateUserCommand.cs))
- [x] Controller só orquestra (validação de e-mail/família + despacho)

### Passo G2: `LoginBasic` despacha comandos, não actions ✅
- [x] Reescrito para `AuthenticateUserCommand`/`CreateUserCommand` direto; gate TOTP de SystemAdmin embutido ([`AuthController.cs:162-205`](backend/Controllers/AuthController.cs#L162-L205))

### Passo G3: Unificar cálculo de disponibilidade de receitas (DRY) ✅
- [x] `IRecipeAvailabilityCalculator`/`RecipeAvailabilityCalculator` em [`backend/Features/Recipes/Services/`](backend/Features/Recipes/Services/RecipeAvailabilityCalculator.cs); loop único; consumido por handler e controller
- _Resíduos migrados para a Rodada 2: testes do calculator (**R2-Q1**) e compilação dos testes quebrada (**R2-Q0**)._

### Passo G4: Consistência de constantes e usings ✅ (parcial)
- [x] `AllowedTabs.*` no seed ([`Program.cs`](backend/Program.cs))
- [x] `using` para encurtar nomes em [`DependencyInjectionExtensions.cs`](backend/Architecture/DependencyInjectionExtensions.cs)
- _Resíduo migrado para a Rodada 2: FQN remanescentes em `RecipesController`/`RecipeQueries` (**R2-G1**)._

---

## ✅ Fase F — Frontend (React, 2 apps) — CONCLUÍDA (manual 2026-06-19)

### Passo F1: Quebrar a god-function `request()` ✅
- [x] `buildHeaders`/`syncPermissionsFromHeaders`/`mapErrorResponse`/`cacheGetResult`/`handleAuthRefresh` extraídos em [`core.ts`](frontend/src/services/api/core.ts)

### Passo F2: Pacote de auth compartilhado entre os 2 frontends ✅
- [x] `tryRefreshToken(apiBase, {jwtKey, refreshKey})` em [`authRefresh.ts`](frontend/src/services/api/authRefresh.ts) (novo nos 2 apps)
- [x] **Fix 2026-06-19:** consumidores órfãos (`authApi.ts`, `index.ts`) corrigidos para importar de `./authRefresh` e usar nova assinatura — type-check de produção verde

### Passo F3: Performance da `ShoppingListPage` ✅
- [x] `useMemo` nas derivações; scroll listener → `position: sticky`; toggle otimista com rollback; `MonthlyExpensesChart` lazy/Suspense isolando `recharts`
- _Resíduo migrado para a Rodada 2: reload redundante (`loadShoppingList()`) no sucesso do toggle (**R2-F1**)._

---

## ✅ Fase D — Banco & Operação — CONCLUÍDA (manual 2026-06-19)

### Passo D1: Garantir índice único em `User.Email` ✅
- [x] `HasIndex(u => u.Email).IsUnique()` ([`AppDbContext.cs:53`](backend/Repositories/AppDbContext.cs#L53)) + `IX_Users_Email` na migração consolidada; gravação em lower-case no handler
- _Resíduo migrado para a Rodada 2: índice case-sensitive → hardening no banco (**R2-D1**)._

### Passo D2: Migração explícita no deploy de produção ✅
- [x] `MigrateAsync()` roda sempre no startup ([`Program.cs:129`](backend/Program.cs#L129))
- _Resíduo migrado para a Rodada 2: corrida de migração ao escalar réplicas (**R2-D2**)._

---

## 🧪 Fase Q — Qualidade (entrelaçada com Iteração 11)

- [x] Testes Jest para as unidades extraídas de `request()` (F1) — [`core.test.ts`](frontend/src/services/api/__tests__/core.test.ts)
- [x] Teste do toggle otimista (cobre o intent do reload redundante) — [`ShoppingListPage.test.tsx`](frontend/src/pages/__tests__/ShoppingListPage.test.tsx)
- [x] **401 aninhado no re-fetch de permissões pós-403 — CONCLUÍDO:** o caminho agora tenta um refresh de token (via `handleAuthRefresh`) antes de deslogar, consistente com o path principal de 401; bloco de logout extraído para `clearSessionAndLogout()` (DRY) em [`core.ts`](frontend/src/services/api/core.ts)

---

## 🤝 Como melhorar futuras interações de sessão

Diretrizes de processo extraídas desta auditoria, para acelerar e dar consistência às próximas sessões:

1. **Persona do Comitê é reutilizável** — ao pedir "análise do comitê", acionar só os esquadrões da frente submetida + os 3 transversais (DB/Segurança/QA), e responder "Nenhuma anomalia detectada nesta área" quando vazio. Sempre ancorar achados em `arquivo:linha` clicável.
2. **Verificar antes de apontar** — a memória registra dívidas (ex.: N+1 em `ShoppingListPage`) que **já foram corrigidas**. Reler o arquivo atual antes de relatar; não regurgitar memória desatualizada.
3. **Fluxo padrão** — análise → plano (este arquivo) → aprovação → implementação completa da fase sem perguntas intermediárias, com `TodoWrite` visível.
4. **Fechamento de fase** — rodar testes (`backend/Tests dotnet test` e `frontend npm run test`), rebuild/restart Docker quando aplicável, depois `commit` + `push` por fase (mensagem `fix:`/`refactor: Fase X — …`), sem incluir `.claude/settings.json`.
5. **Priorização** — Segurança (Fase S) antes de arquitetura/perf; itens de baixo risco e alto impacto primeiro.

---

## 📌 Ordem de execução recomendada (Rodada 1)

`S1 → S2 → G1 → G3 → F3 → F1 → D1 → (demais)` — segurança e DRY de alto impacto primeiro; refatorações de frontend ancoradas na chegada da suíte Jest (Iteração 11). **Rodada 1 concluída.**

---

# 🔁 Rodada 2 — Resíduos da auditoria (Comitê 2026-06-19)

> Itens remanescentes após a implementação manual das fases G/F/D, todos migrados para cá. Cada passo é independente e commitável.
>
> **Status do bloqueante do frontend (`tryRefreshToken` órfão): já corrigido.** Surgiu um **novo bloqueante no backend (R2-Q0)**: as mudanças de assinatura da Rodada 1 quebraram a compilação do projeto de testes.

## ✅ R2-Q0 — Projeto de testes do backend não compila (BLOQUEANTE) — RESOLVIDO
- [x] Testes atualizados para as novas assinaturas da Rodada 1 (`RecipesControllerTests`, `GetRecipesByAvailableIngredientsQueryHandlerTests`, `CreateUserCommandHandlerTests`)
- [x] **Nota atendida:** em vez de injetar `IConfiguration` cru, foi criada a abstração [`ISuperAdminPolicy`/`SuperAdminPolicy`](backend/Architecture/Security/ISuperAdminPolicy.cs) (lê `SuperAdminEmails`), injetada em `CreateUserCommandHandler` e registrada na DI — handler desacoplado e testável
- **Verificado 2026-06-19:** `dotnet build Tests/HomeSync.Api.UnitTests.csproj` ✅ (0 erros) e `dotnet test` ✅ **422/422 passando**.

## ✅ R2-Q1 — Testes do `RecipeAvailabilityCalculator` — CONCLUÍDO
- [x] `RecipeAvailabilityCalculatorTests` criado em [`backend/Tests/Features/Recipes/Services/`](backend/Tests/Features/Recipes/Services/RecipeAvailabilityCalculatorTests.cs) (incluído nos 422 testes verdes)

## ✅ R2-G1 — Encurtar nomes totalmente qualificados (nit) — CONCLUÍDO
- [x] `using HomeSync.Api.Features.Recipes.Services;` em [`RecipesController.cs:10`](backend/Controllers/RecipesController.cs#L10) e [`RecipeQueries.cs:7`](backend/Features/Recipes/RecipeQueries.cs#L7); campo/ctor usam o nome curto `IRecipeAvailabilityCalculator`

## ✅ R2-F1 — Toggle otimista sem reload redundante (perf) — CONCLUÍDO
- [x] `loadShoppingList()` removido do caminho de sucesso de `handleToggleCheck` ([`ShoppingListPage.tsx:87`](frontend/src/pages/ShoppingListPage.tsx#L87)); reload mantido só no rollback/erro
- [x] **Teste corrigido:** o teste original (`avoid race conditions`, duplo-clique no mesmo checkbox) descrevia um cenário impossível na UI — ao marcar, o item sai da lista de pendentes. Reescrito em [`ShoppingListPage.test.tsx`](frontend/src/pages/__tests__/ShoppingListPage.test.tsx) para validar o intent real do F1: update otimista + **`getAll` não é re-chamado** no sucesso, + rollback no erro. **2/2 passando.**

## ✅ R2-D1 — Unicidade de e-mail case-insensitive no banco — CONCLUÍDO (via `citext`)
- [x] Extensão `citext` habilitada: `modelBuilder.HasPostgresExtension("citext")` ([`AppDbContext.cs:38`](backend/Repositories/AppDbContext.cs#L38)) + `Npgsql:PostgresExtension:citext` na migração consolidada
- [x] Coluna `User.Email` mapeada para `citext` ([`AppDbContext.cs:54`](backend/Repositories/AppDbContext.cs#L54); migração `Email = column(type: "citext")`)
- [x] `HasIndex(u => u.Email).IsUnique()` agora é case-insensitive por construção (comparação do `citext`) — defesa em profundidade independente do app gravar lower-case
- **Verificado:** snapshot e migração `20260619213518_InitialCreate` consistentes; build do backend ✅.

## 🗄️ R2-D2 — `MigrateAsync` no startup vs. múltiplas réplicas (operacional)
- [ ] Ao escalar para >1 instância, mover a migração para um *init job*/etapa de pipeline dedicada (ou lock distribuído), em vez de cada réplica chamar `MigrateAsync()` no boot
- **Por quê:** corrida de migração concorrente. Para 1 instância atual está ok — registrar como condição de escala.

## 🛡️ R2-S1 — User enumeration no `LoginBasic` (informativo, baixa prioridade)
- [ ] Avaliar se o fluxo "login-ou-cadastro num passo" deve uniformizar respostas (e-mail existente+Name → erro de senha vs. e-mail novo → cria conta são observáveis distintos)
- **Por quê:** inerente ao recurso, não regressão. Só decidir conscientemente o trade-off UX × privacidade.

## ✅ R2-Q2 — Config do Jest (entrelaçada com Iteração 11) — CONCLUÍDO
- [x] `types: ["jest","node","@testing-library/jest-dom"]` no `tsconfig.test.json` resolve `global` (logger.test) e `toBeInTheDocument` (DietDiary)
- [x] **Resíduos encontrados e corrigidos nesta sessão:** (a) `ignoreDeprecations: "6.0"` para silenciar o `TS5107` (`moduleResolution=node10` deprecado); (b) `vite/client` re-adicionado ao `types` (o override do test config o havia removido, quebrando as declarações de `*.module.css` → 4 erros `TS2307`)
- **Verificado:** `tsc -p tsconfig.json` ✅ e `tsc -p tsconfig.test.json` ✅ (ambos exit 0); `npx jest` ✅ **111/111 passando**.

---

## 📌 Ordem de execução recomendada (Rodada 2)

`R2-Q0 (bloqueante) → R2-Q1 → R2-G1 → R2-F1 → R2-D1 → R2-Q2 → (R2-D2/R2-S1 quando relevante)` — desbloquear a compilação dos testes primeiro, depois fechar a dívida de cobertura e os nits de baixo custo; R2-D2/R2-S1 são condicionais (escala / decisão de produto).

> **Status 2026-06-19 (verificação final):** ✅ **Todos os itens de código concluídos e verificados** — R2-Q0, R2-Q1, R2-G1, R2-F1, R2-D1 (via `citext`), R2-Q2 e o 401-aninhado da Fase Q (backend **422/422**, frontend **111/111**, type-checks `tsconfig.json`/`tsconfig.test.json` limpos).
>
> ⏳ **Não-itens (decisões/condições registradas, sem mudança de código):**
> - **R2-D2** — `MigrateAsync` no boot está OK para 1 instância. **Condição de escala:** ao subir >1 réplica, mover a migração para um *init job*/etapa de pipeline (ou lock distribuído). Não fazer agora.
> - **R2-S1** — o fluxo "login-ou-cadastro num passo" tem enumeration inerente ao recurso (não é regressão). **Decisão consciente:** manter o UX de um passo; revisitar só se privacidade de existência de conta virar requisito.

### Mapa dos resíduos da Rodada 1 → Rodada 2

| Origem (Rodada 1) | Item Rodada 2 | Tipo |
|---|---|---|
| G1 (`CreateUserCommand`/handler assinatura) | **R2-Q0** | 🔴 Bloqueante (testes não compilam) |
| G3 (`RecipeAvailabilityCalculator` sem testes) | **R2-Q1** + **R2-Q0** | 🧪 Cobertura |
| G4 (FQN não encurtados) | **R2-G1** | ⚙️ Nit |
| F3 (reload redundante no toggle) | **R2-F1** | 🟡 Perf |
| D1 (índice case-sensitive) | **R2-D1** ✅ (citext) | 🗄️ Hardening |
| D2 (`MigrateAsync` em réplicas) | **R2-D2** (condição de escala) | 🗄️ Operacional |

---

# 🔁 Rodada 3 — Auditoria da camada de Auth/Permissão (Comitê 2026-06-19)

> Foco: material novo não rastreado (`backend/Filters/FamilyAccessFilterAttribute.cs`) + camada de auth/permissão (`FamilyController`, `UsersController`, `PermissionMiddleware`, `TabAuthorizationHandler`). Cluster único e coeso: **"Auth/Permissão — DRY & consistência de cache"**. Cada passo é independente e commitável.
>
> **✅ STATUS: IMPLEMENTADO E VERIFICADO 2026-06-19** — record `Models/CachedUserPermissions.cs (Role, AllowedTabs, FamilyId)`; `PermissionMiddleware` grava em `HttpContext.Items["UserPermissions"]`; filtros leem de `Items` com fallback DB; todos os `Set` migrados para o record (zero tupla antiga). Build backend **0 warnings**, `dotnet test` **429/429** ✅.

## ⚙️🛠️ Achados (Backend)

### ✅ R3-B1 🟡 — Filtros novos re-consultam o banco ignorando o cache de permissões
- [x] `FamilyAccessFilterAttribute` ([`FamilyAccessFilterAttribute.cs:26`](backend/Filters/FamilyAccessFilterAttribute.cs#L26)) e `RequireSystemAdminAttribute` ([`:51`](backend/Filters/FamilyAccessFilterAttribute.cs#L51)) disparam `GetUserByIdQuery` no banco **a cada request**, ignorando o cache `CacheKeys.GetUserPermissionsKey` que o [`PermissionMiddleware.cs:43`](backend/Middleware/PermissionMiddleware.cs#L43) (que roda **antes** do filtro) e o [`TabAuthorizationHandler.cs:38`](backend/Authorization/TabAuthorizationHandler.cs#L38) já mantêm.
- [x] **Fix:** o filtro lê `(Role, AllowedTabs)` do `IMemoryCache` (`TryGetValue`) → zero viagem ao banco. Opcional: `PermissionMiddleware` guarda o dado em `HttpContext.Items` para reuso por todos os downstream em uma única resolução por request.
- **🛡️ Guard-rail (VERIFICADO):** ler do **cache**, NUNCA do claim cru do JWT. O cache é a fonte da verdade e é invalidado/reescrito em **todo** caminho que muda permissão (`UpdateMemberRoleCommand:104`, `RemoveFromFamilyCommand:73`, `HandleFamilyAdminTransferCommand:78`, `AuthenticateUserCommand:65`, `FamilyController.CreateFamily:53`/`JoinFamily:82`/`LeaveFamily:211`, `UsersController.DeleteUser:122`, `DeleteUserAccountCommand:88`). O claim do JWT não é reescrito até relogar/refresh → ficaria obsoleto.

### ✅ R3-B2 🟡 — `[RequireSystemAdmin]` aplicado de forma inconsistente (DRY)
- [x] O filtro foi criado mas só está em [`FamilyController.cs:149`](backend/Controllers/FamilyController.cs#L149) (`GetAllFamilies`). As checagens equivalentes de SystemAdmin em [`UsersController.cs:78-82`](backend/Controllers/UsersController.cs#L78-L82) (`GetAllUsers`) e [`:103-107`](backend/Controllers/UsersController.cs#L103-L107) (`DeleteUser`) seguem inline e duplicadas — substituir pelo filtro.

### ✅ R3-B3 🟡 — `UsersController.GetUser` consulta o mesmo `id` 2x
- [x] [`UsersController.cs:53`](backend/Controllers/UsersController.cs#L53) carrega `target` e [`:62`](backend/Controllers/UsersController.cs#L62) re-consulta o mesmo `id`. Reusar o objeto já carregado.

### ✅ R3-B4 🟡 — Lógica de negócio no controller (`LeaveFamily`)
- [x] [`FamilyController.cs:200-208`](backend/Controllers/FamilyController.cs#L200-L208) reseta `Role`/`AllowedTabs`/`FamilyId` no controller — viola "controllers só orquestram". Extrair um `LeaveFamilyCommand` handler (espelha o `HandleFamilyAdminTransferCommand` existente).

### ✅ R3-QA 🧪 — Filtros novos sem cobertura
- [x] Criar testes unitários para `FamilyAccessFilterAttribute` e `RequireSystemAdminAttribute` (caminhos own-family / system-admin / `ForbiddenException`) em `Tests/Filters/`.

## ✅ Áreas auditadas SEM anomalia nova (não re-levantar)
- **N+1 backend:** `ShoppingQueries`/`MealPlanQueries`/`RecipeQueries` usam batch + agregação em memória (dicionários) — sem N+1.
- **Frontend `core.ts`:** já bem decomposto (Fase F1). Nit opcional: extrair o bloco de refresh de permissões pós-403 ([`core.ts:190-222`](frontend/src/services/api/core.ts#L190-L222)) para um helper, por simetria.
- **Banco:** migração consolidada `20260619213518_InitialCreate` + `citext` consistentes (R2-D1).

## 📌 Ordem de execução recomendada (Rodada 3)

`R3-B1 (cache/HttpContext.Items) → R3-B2 (aplicar filtro) → R3-B3 → R3-B4 → R3-QA` — eliminar as viagens redundantes ao banco e unificar a checagem primeiro; depois nits e cobertura.

> **Frentes ainda não auditadas** (próxima fatia): `ShoppingController`/`PantryController`/`DietController` (regras vs. orquestração), `GeminiService` (519 linhas), `SystemLogsQueries` (614 linhas) e inline-styles do frontend (dívida já conhecida — Fase C).

---

# 🔁 Rodada 4 — Auditoria pós-R3 + extensão do `[FamilyAccessFilter]` (Comitê 2026-06-19)

> Foco: verificação do R3 (✅ ok) + varredura dos endpoints que recebem `familyId`. Achado de segurança real: o novo filtro não foi aplicado a um endpoint que precisa dele.

## 🛡️ R4-S1 🔴 — IDOR: `ShoppingController.GetFamilyLogs` lê logs de qualquer família
- [ ] [`ShoppingController.cs:300`](backend/Controllers/ShoppingController.cs#L300) recebe `[FromQuery] string familyId` e dispara `GetFamilyAuditLogsQuery(familyId)` ([`:307`](backend/Controllers/ShoppingController.cs#L307)) **sem nenhuma checagem de acesso** — qualquer usuário autenticado pode passar um `familyId` arbitrário e ler os logs de auditoria de outra família. Os endpoints equivalentes em `FamilyController` ([`:94`](backend/Controllers/FamilyController.cs#L94),[`:131`](backend/Controllers/FamilyController.cs#L131)) já têm o `[FamilyAccessFilter]`.
- [ ] **Fix:** anotar o endpoint com `[Filters.FamilyAccessFilter("error.onlyQueryOwnFamilyData")]`. O filtro lê de `context.ActionArguments["familyId"]`, que inclui parâmetros `[FromQuery]` — funciona sem alterar o filtro.
- [ ] Adicionar teste de integração/controller cobrindo o 403 para `familyId` de outra família.

## ⚙️ R4-B1 🟡 — `UsersController.GetUser` ainda consulta o requester no banco
- [ ] [`UsersController.cs:45`](backend/Controllers/UsersController.cs#L45) faz `GetUserByIdQuery(requestingUserId)` para obter Role/FamilyId do solicitante — dado que já está em `HttpContext.Items["UserPermissions"]` (agora com `FamilyId`, pós-R3). Ler de lá e dropar 1 query no banco. (Manter o `target` query, que é outro usuário.)

## 🧪 R4-QA — Lacunas de cobertura dos filtros (resíduo do R3-QA)
- [ ] `FamilyAccessFilterAttribute`: cobrir caminho **fallback família-errada → Forbidden** e **sem `familyId` arg → passa**.
- [ ] `RequireSystemAdminAttribute`: cobrir **fallback requester null/não-admin → Forbidden**.

## 📋 R4-AUDIT — Próxima fatia de auditoria (ainda não inspecionada)
- [ ] `GeminiService` (519 linhas) — tratamento de erro/timeout/sanitização de prompt da IA.
- [ ] `SystemLogsQueries` (614 linhas) — maior arquivo do backend; filtros/paginação/índices.
- [ ] Inline-styles do frontend (609 ocorrências / 31 arquivos) — dívida já mapeada na Fase C.

## 📌 Ordem de execução recomendada (Rodada 4)

`R4-S1 (segurança 🔴 primeiro) → R4-B1 → R4-QA → R4-AUDIT` — fechar o IDOR imediatamente; depois nit de perf, cobertura e a próxima fatia de auditoria.
