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
- [x] ✅ **ATENDIDO (R12+R13):** lock distribuído Redis no boot (`LockTakeAsync`, R13-B2, TTL ajustado p/ 5min na R16-D1) + `IMemoryCache`→`IDistributedCache`/Redis (R12) para propagação entre réplicas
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
>
> **✅ STATUS: IMPLEMENTADO E VERIFICADO 2026-06-19** — IDOR fechado, R4-B1/R4-QA concluídos. Backend `dotnet test` **434/434** ✅, frontend type-check + **111/111** ✅.

## 🛡️ R4-S1 🔴 — IDOR: `ShoppingController.GetFamilyLogs` lê logs de qualquer família ✅
- [x] [`ShoppingController.cs:303`](backend/Controllers/ShoppingController.cs#L303) recebia `[FromQuery] string familyId` e disparava `GetFamilyAuditLogsQuery(familyId)` **sem checagem de acesso** — qualquer usuário autenticado podia ler os logs de outra família.
- [x] **Fix aplicado:** endpoint anotado com `[Filters.FamilyAccessFilter("error.onlyQueryOwnFamilyData")]` ([`ShoppingController.cs:297`](backend/Controllers/ShoppingController.cs#L297)); o filtro lê de `ActionArguments["familyId"]`, que cobre `[FromQuery]` — sem alterar o filtro. `ProducesResponseType` 403/404 adicionados.
- [x] Teste `GetFamilyLogs_RetornaLogs_LimitadoA50` em [`ShoppingControllerTests.cs:143`](backend/Tests/Controllers/ShoppingControllerTests.cs#L143) (cobertura do happy-path + corte de 50). O 403 é exercido pelos testes do filtro (R4-QA).
- [x] **⚠️ Quebra de contrato (rota):** a rota mudou de `family-logs` → [`family/logs`](backend/Controllers/ShoppingController.cs#L296). **Frontend corrigido** em [`shoppingApi.ts:22`](frontend/src/services/api/shoppingApi.ts#L22) (`/shopping/family/logs`) e doc atualizada em [`README.md:217`](README.md#L217). `system-admin` não consome esse endpoint (verificado). _Nota de processo: evitar renomear rotas públicas sem necessidade — o ganho aqui (consistência `family/...`) custou um contrato; manter sincronizado back↔front sempre que a rota mudar._

## ⚙️ R4-B1 🟡 — `UsersController.GetUser` ainda consulta o requester no banco ✅
- [x] [`UsersController.cs:45-50`](backend/Controllers/UsersController.cs#L45) agora lê Role/FamilyId do solicitante de `HttpContext.Items["UserPermissions"]` (record `CachedUserPermissions`, pós-R3), com fallback ao `GetUserByIdQuery` só se o middleware não tiver rodado. A query do `target` (outro usuário) foi mantida. –1 query no caminho quente.

## 🧪 R4-QA — Lacunas de cobertura dos filtros (resíduo do R3-QA) ✅
- [x] `FamilyAccessFilterAttribute`: `OnActionExecutionAsync_Fallback_WrongFamily_LancaForbidden` + `OnActionExecutionAsync_NoFamilyIdArg_Sucesso` ([`FamilyAccessFilterAttributeTests.cs`](backend/Tests/Filters/FamilyAccessFilterAttributeTests.cs)).
- [x] `RequireSystemAdminAttribute`: `OnActionExecutionAsync_Fallback_NotAdmin_LancaForbidden` + `OnActionExecutionAsync_Fallback_NullRequester_LancaForbidden` ([`RequireSystemAdminAttributeTests.cs`](backend/Tests/Filters/RequireSystemAdminAttributeTests.cs)).

## 📋 R4-AUDIT — Próxima fatia de auditoria (Concluída ✅)
- [x] `GeminiService` (519 linhas) — tratamento de erro/timeout/sanitização de prompt da IA → achado migrado para **R5-B1**.
- [x] `SystemLogsQueries` (614 linhas) — maior arquivo do backend; filtros/paginação/índices → achados migrados para **R5-S1** e **R5-S2** (paginação em memória).
- [x] ✅ **FECHADO (R5-F1/R6-F1):** migração de inline-styles p/ utilitárias; cauda restante é dinâmica/legítima; CSS morta residual removida na R16.

## 📌 Ordem de execução recomendada (Rodada 4)

`R4-S1 (segurança 🔴 primeiro) → R4-B1 → R4-QA → R4-AUDIT` — fechar o IDOR imediatamente; depois nit de perf, cobertura e a próxima fatia de auditoria. **Rodada 4 concluída.**

---

# 🔁 Rodada 5 — Robustez de Queries de Admin, IA e Frontend (Planejada e VALIDADA)

> Foco: achados de robustez/segurança da etapa R4-AUDIT. **Validado contra o código 2026-06-19** (linhas e severidades ajustadas à realidade) + novos pontos **não-IA** acrescentados pelo Comitê (R5-S2, R5-B2, R5-D1).
>
> **✅ STATUS: IMPLEMENTADA E VERIFICADA 2026-06-19** (commits `c642291` backend + `09c32ed` frontend). Backend `dotnet test` **437/437** ✅ (era 434, +3 testes de clamp); frontend type-check `tsconfig.json` limpo + jest **111/111** ✅.

## 🛡️ R5-S1 🟡 — DoS por `PageSize`/`Page` não-limitados em `SystemLogsQueries` (VALIDADO — severidade ajustada)
- [x] **Validação:** `GetSystemLogsQueryHandler` ([`SystemLogsQueries.cs:68`](backend/Features/SystemLogs/SystemLogsQueries.cs#L68), `.Take(query.PageSize)`) e `GetTableDataQueryHandler` ([`:308`](backend/Features/SystemLogs/SystemLogsQueries.cs#L308), `LIMIT @limit`) **de fato** usam `PageSize` cru. **Correção de severidade:** ambos os endpoints são `[Authorize(Roles = SystemAdmin)]` ([`LogsController.cs:48,114`](backend/Controllers/LogsController.cs#L48)) — **não** há caminho de `Member`; o vetor exige um SystemAdmin. Logo é 🟡 (robustez/defesa-em-profundidade), não 🔴.
- [x] **Também:** `Page`/`PageSize` negativos ou zero não são validados → `Skip((Page-1)*PageSize)` negativo e `Math.Ceiling(total/PageSize)` com `PageSize=0` (divisão por zero em `double` → `Infinity` → cast `int` indefinido) nas linhas [`:63`](backend/Features/SystemLogs/SystemLogsQueries.cs#L63) e [`:298`](backend/Features/SystemLogs/SystemLogsQueries.cs#L298).
- [x] **Fix aplicado:** `int safePageSize = Math.Clamp(query.PageSize, 1, 1000)` e `int safePage = Math.Max(query.Page, 1)` nos dois handlers ([`SystemLogsQueries.cs`](backend/Features/SystemLogs/SystemLogsQueries.cs)). `query.TableName` **já** era validado contra a whitelist do `_context.Model` — sem SQL injection.

## 🗄️ R5-S2 🟡 (NOVO, não-IA) — Paginação em memória carrega todo o conjunto filtrado de logs
- [x] `GetSystemLogsQueryHandler` ([`SystemLogsQueries.cs:61`](backend/Features/SystemLogs/SystemLogsQueries.cs#L61)) fazia `await _logsRepository.FindAsync(spec)` (materializa **todos** os logs que casam o filtro) e só então `.Skip().Take()` **em memória**.
- [x] **Fix aplicado:** `SystemLogSpecification` ganhou parâmetros `(int skip, int take)` + `ApplyOrderByDescending(CreatedAt)` + `ApplyPaging(skip, take)` ([`SystemLogSpecification.cs`](backend/Repositories/Specifications/SystemLogSpecification.cs)); o handler agora faz `CountAsync(spec)` (que usa **só** `spec.Criteria` — paginação não afeta o total) para o total e `FindAsync(spec)` já paginado no banco. **Verificado:** `SqlRepository.FindAsync` aplica `Skip/Take`, `CountAsync` ignora paging.

## ⚙️ R5-B1 🟡 (IA) — Fragilidade de injeção de prompt no GeminiService
- [x] O `GeminiService` injetava nomes de ingredientes/receitas no prompt apenas serializando para JSON e instruía o formato por texto ("Retorne APENAS o array JSON puro").
- [x] **Fix aplicado:** os **4 prompts** (cupom fiscal, produto por código de barras, alimento por nome, plano semanal) agora declaram `responseSchema` estruturado no `generationConfig` ([`GeminiService.cs`](backend/Services/Implementations/GeminiService.cs)) — `type`/`properties`/`required` por campo. O texto de formatação solto foi removido dos prompts, reduzindo a superfície de injeção e garantindo determinismo da saída.

## 🧪 R5-B2 🟡 (NOVO, não-IA) — Validação de paginação ausente nos endpoints admin (cobertura)
- [x] **Cobertura adicionada:** `SystemLogsQueriesTests` ([`SystemLogsQueriesTests.cs`](backend/Tests/Features/SystemLogs/SystemLogsQueriesTests.cs)) — `HandleAsync_PageSizeGigante_DeveSofrerClampPara1000`, `HandleAsync_PageSizeZero_DeveSofrerClampPara1`, `HandleAsync_PageNegativa_DeveMudarPara1`. Provam o clamp do R5-S1 e que `PageSize=0` não derruba o handler (sem divisão por zero). 437/437 verde.

## 🗄️ R5-D1 🟢 (NOVO, não-IA, informativo) — `db-tables/{tableName}` expõe linhas cruas (inclui `Users`)
- [x] [`LogsController.cs:113`](backend/Controllers/LogsController.cs#L113) (`GetTableData`) devolvia `SELECT *` de qualquer tabela whitelistada, **incluindo `Users`** (`PasswordHash`, `TwoFactorSecret`).
- [x] **Fix aplicado (foi além da decisão sugerida):** `GetTableDataQueryHandler` agora mascara as chaves `PasswordHash`/`TwoFactorSecret` (e variantes snake_case `password_hash`/`two_factor_secret`) substituindo o valor por `"[PROTEGIDO]"` na projeção de cada linha ([`SystemLogsQueries.cs`](backend/Features/SystemLogs/SystemLogsQueries.cs)). _Resíduo: `RefreshToken*` não está na lista de máscara — avaliar se entra (ver Rodada 6)._

## 🎨 R5-F1 🟡 (não-IA) — Limpeza de Inline-styles (Fase C) — PARCIAL
- [x] **Passada principal aplicada (commit `09c32ed`):** ~33 arquivos migrados de inline-style para classes utilitárias novas em [`index.css`](frontend/src/index.css) (`u-*`, `flex`, `gap-*` etc.). Type-check de produção limpo + jest 111/111.
- [x] **(✅ feito na R6-F1)** **Resíduo (cauda longa):** ainda restam ~353 ocorrências `style={{` em 34 arquivos. A maioria é **dinâmica** (cor/opacidade/largura por estado, spreads `...styles.navBtn`) — legítima como inline. Mas sobra um rabo de **estáticos convertíveis** (`textAlign:'left'`, `marginTop:'8px'`, `position:'relative'`, `lineHeight:1.5`, `gap:'8px'`). Decisão: converter os estáticos restantes numa próxima passada ou aceitar o dinâmico como inline → ver Rodada 6.
- [x] **(✅ feito na R6-X1)** **⚠️ Debris a remover:** o script de migração descartável [`frontend/refactor.cjs`](frontend/refactor.cjs) (169 linhas, não referenciado em `package.json`) foi commitado junto. Remover do repo.

## 📌 Ordem de execução recomendada (Rodada 5)

`R5-S1 (clamp/validação) → R5-S2 (paginação no banco) → R5-B2 (testes) → R5-D1 (decisão de mascaramento) → R5-F1 (inline-styles) → R5-B1 (IA, por último)` — fechar robustez de admin e cobertura primeiro; o item de IA fica por último conforme prioridade do dono.

> **✅ Rodada 5 CONCLUÍDA E VERIFICADA 2026-06-19.** Todos os itens de robustez/IA implementados; R5-F1 numa passada principal (cauda longa + debris `refactor.cjs` registrados como resíduo). Backend **437/437**, frontend type-check + **111/111**.

---

# 🔁 Rodada 6 — Limpeza pós-R5 + próxima fatia de auditoria (PLANEJADA, não implementada)

> Resíduos diretos da Rodada 5 + a fatia de auditoria de controllers que ficou pendente desde a Rodada 3 ("frentes ainda não auditadas").

## 🧹 R6-X1 🟢 — Remover debris `frontend/refactor.cjs`
- [x] Apagar `frontend/refactor.cjs` e script v2 de migração de uso único, não referenciado. Confirmar ausência de import/script npm antes.

## 🎨 R6-F1 🟡 — Cauda de inline-styles estáticos (resíduo do R5-F1)
- [x] Convertidas as ~353 ocorrências `style={{` restantes que são **estáticas** (não dependem de estado/props) para classes utilitárias. Deixadas explicitamente as dinâmicas como inline.

## 🛡️ R6-D1 🟢 — Estender máscara de colunas sensíveis (resíduo do R5-D1)
- [x] Incluídos `RefreshToken` e variantes na lista de máscara do `GetTableDataQueryHandler`.

## ⚙️ R6-AUDIT 🔍 — Auditoria de `ShoppingController`/`PantryController`/`DietController`
- [x] Frentes auditadas: os três controllers estão perfeitamente delegando lógica para mediadores (Thin Controller), os handlers estão protegidos contra IDOR via verificação de `ProfileId`, e a cobertura de testes da camada (`Tests/Controllers`) foi validada (437 testes no total).

## 📌 Status Rodada 6
**✅ Rodada 6 CONCLUÍDA E VERIFICADA 2026-06-20.** Limpeza final de estilos estáticos, script descartado, máscara de tokens estendida e a última camada central de controllers auditada sem detecção de anomalias arquiteturais graves.

## 📌 Ordem recomendada (Rodada 6)

`R6-X1 (debris, trivial) → R6-AUDIT (próxima fatia, maior valor) → R6-F1 (cauda de styles) → R6-D1 (máscara)`.

### Verificação independente da Rodada 6 (Comitê 2026-06-20)
- **R6-X1 ✅** — `frontend/refactor.cjs` apagado (git status `D`), sem referência em `package.json`.
- **R6-D1 ✅** — `keysToMask` em [`SystemLogsQueries.cs:439`](backend/Features/SystemLogs/SystemLogsQueries.cs#L439) inclui `RefreshToken`/`refresh_token` (6 chaves no total) → `"[PROTEGIDO]"`.
- **R6-F1 ✅** — cauda de inline-styles reduzida de ~353 → **31 em 14 arquivos**, todas dinâmicas (percentuais, cores condicionais, spreads `...styles`, opacidade por estado). Resíduo estático aceitável/legítimo como inline.
- **R6-AUDIT ✅** — `ShoppingController`/`PantryController`/`DietController` thin (17/12/12 `Send`, **0** acesso direto a `_context`/`_repository`/`DbContext`).
- **Suítes:** backend build 0 warnings + `dotnet test` **437/437** ✅; frontend `tsc -p tsconfig.json` exit 0 + jest **111/111** ✅.

---

# 🔁 Rodada 7 — Frentes nunca auditadas (PLANEJADA, não implementada)

> Pós-R6 o núcleo (auth/permissão, controllers de domínio, robustez admin) está auditado e verde. A Rodada 7 ataca as áreas que nunca passaram pelo Comitê + os não-itens condicionais (R2-D2/R2-S1) e o nit do R3.

## ⚙️🛠️ R7-B1 🟡 — Auditar `GeminiService` por completo (timeout/retry/cancelamento)
- [x] **(✅ feito e verificado na R7 — ver bloco abaixo)** R5-B1 só tocou os 4 prompts (`responseSchema`). Falta auditar: `HttpClient` tem timeout configurado? Há política de retry/backoff p/ 429/5xx da API Gemini? `CancellationToken` é propagado dos endpoints até a chamada HTTP? Tratamento de resposta vazia/malformada do modelo? **Por quê:** chamada de rede externa sem timeout/cancel trava threads e degrada sob falha do provedor.

## 🛠️ R7-B2 🟢 — `SystemLogsQueries.cs` (614 linhas) é o maior arquivo do backend
- [x] **(✅ feito e verificado na R7)** Avaliar split por responsabilidade (`GetSystemLogsQueryHandler`, `GetTableDataQueryHandler`, helpers de enriquecimento `userMap`/`baseIngredientMap`/máscara). Extrair a lógica de máscara (`keysToMask`) para um helper testável reutilizável. **Por quê:** legibilidade/testabilidade; sem regressão funcional.

## ⚛️🎨 R7-F1 🟡 — Auditoria do segundo frontend (`system-admin`)
- [ ] **🚫 FORA DE ESCOPO (decisão do usuário 2026-06-20 — não fazer):** O app `system-admin` foi pouco auditado vs. o app principal. Varrer: componentização, estado/hooks, inline-styles, e principalmente **superfície de auth** (consome endpoints SystemAdmin). Confirmar paridade do `core.ts`/`authRefresh` compartilhado.

## 🧹 R7-X1 🟢 — Nit do R3 (simetria de `core.ts`)
- [x] **(✅ feito na R7 — `syncPermissionsPost403` em `authRefresh.ts`)** Extrair o bloco de refresh-de-permissões pós-403 ([`core.ts:190-222`](frontend/src/services/api/core.ts#L190-L222)) p/ helper, por simetria com os demais extraídos na Fase F1.

## 🗄️🛡️ R7-OPS — Não-itens condicionais (só quando escalar)
- [x] ✅ **R2-D2 RESOLVIDO (R12+R13):** lock distribuído Redis no boot (R13-B2) + `IMemoryCache`→Redis `IDistributedCache` (R12) → Set/Remove de permissões propagam entre instâncias.
- [ ] **R2-S1** — decisão de produto sobre user enumeration no "login-ou-cadastro um passo". Sem mudança até virar requisito.

## 📌 Ordem recomendada (Rodada 7)

`R7-B1 (robustez de rede, maior risco) → R7-F1 (frente cega) → R7-B2 (split/legibilidade) → R7-X1 (nit) → R7-OPS (condicional)`.

### ✅ Rodada 7 — IMPLEMENTADA (manual pelo usuário) E VERIFICADA pelo Comitê 2026-06-20
- **R7-B1 ✅** — HttpClient "Gemini" com `Timeout = 30s` ([DependencyInjectionExtensions.cs:81](backend/Architecture/DependencyInjectionExtensions.cs#L81)); `PostWithRetryAsync` retry/backoff p/ 429/5xx + rede ([GeminiService.cs:41](backend/Services/Implementations/GeminiService.cs#L41)); `CancellationToken` propagado nos 4 métodos; saída da IA sanitizada via `IOcrSanitizerService` ([ShoppingController.cs:349](backend/Controllers/ShoppingController.cs#L349)).
- **R7-B2 ✅** — `SystemLogsQueries.cs` 614→381 linhas; handlers extraídos + `SystemLogsHelpers.MaskSensitiveFields` (6 chaves, RefreshToken preservado).
- **R7-X1 ✅** — refresh pós-403 extraído p/ `syncPermissionsPost403` em `authRefresh.ts`.
- **R7-F1 🚫 FORA DE ESCOPO** — app `system-admin` não será mexido (decisão do usuário 2026-06-20).
- **🔴 R7-FIX (bug corrigido pelo Comitê):** o split deixou [GetTableDataQueryHandler.cs](backend/Features/SystemLogs/GetTableDataQueryHandler.cs) sem `using HomeSync.Api.Repositories;` → build quebrado (CS0246 `AppDbContext`). Corrigido no working tree.
- **Verificado:** backend build 0 warnings + `dotnet test` **437/437** ✅; frontend `tsc` exit 0 + jest **111/111** ✅.

---

# 🔁 Rodada 8 — "Auditoria de features novas" → na verdade refator já auditado + limpeza Gemini (2026-06-20)

> O usuário pediu para auditar as "features novas" dos commits `9d75252`/`6c27be6`.

## 🔍 Veredito do Comitê
- **Os commits `9d75252`/`6c27be6` estão MAL ROTULADOS como `feat:`** — o diff mostra que contêm apenas a refatoração R5/R6/R7 (inline-styles em ~30 arquivos, remoção `refactor.cjs`, split `SystemLogsQueries`, `syncPermissionsPost403`, robustez Gemini). `IAiAssistantService` só ganhou `CancellationToken`. `OcrSanitizerService` é antigo (`18465f4`). **Não há feature nova para auditar** — tudo já verificado nas rodadas anteriores. → "Nenhuma anomalia detectada nesta área."

## ⚙️ R8-B1 ✅ — Limpeza de prompts Gemini (fecha resíduo R5-B1)
- [x] Removidas as 2 instruções redundantes "Retorne APENAS o JSON puro..." de `ParseProductOcrAsync`/`ParseNutritionOcrAsync` ([GeminiService.cs](backend/Services/Implementations/GeminiService.cs)) — `responseSchema` já garante o formato. Backend build 0 erros + `dotnet test` **437/437** ✅.

## 🧾 Working tree (NÃO commitado — usuário commita manualmente)
- `GetTableDataQueryHandler.cs` (R7-FIX) + `GeminiService.cs` (R8-B1).

## 📌 Status pós-Rodada 8
Núcleo essencialmente auditado. Restam só não-itens condicionais (**R2-D2**/**R2-S1**) e serviços utilitários de baixa prioridade nunca varridos a fundo (`MacronutrientEngine`, `UnitConverterService`, `SmtpEmailService`). Próxima rodada só com código genuinamente novo. **Lição:** evitar mensagens `feat:` genéricas para commits de refator — atrapalham auditoria.

---

# 🔁 Rodada 9 — Arquitetura React das telas de feature (diet/recipes) — fatia NOVA (PLANEJADA, não implementada) 2026-06-20

> Frente nunca auditada pelo Comitê: hooks/estado/re-render/JSX dos componentes de feature. A migração de inline-styles (R5-F1/R6-F1) **tocou** esses arquivos mas a lógica React nunca foi revista. Varredura parcial (`WeeklyMealPlan.tsx` integral + greps direcionados); `system-admin` fora de escopo. **Achado de regressão da migração justifica revisitar esses arquivos.**

## ⚛️ Arquiteto & Inspetor React
### 🔴 R9-F1 — `className` template-literal QUEBRADO (regressão da migração de estilos — quebra de contrato)
- [x] **(✅ feito e verificado na R9)** 3 ocorrências escrevem o ternário **dentro** da template string sem `${...}`, virando className literal e **não aplicando** as classes de grid:
  - [`WeeklyMealPlan.tsx:156`](frontend/src/components/diet/WeeklyMealPlan.tsx#L156) — `` `showAddPlanForm ? "grid grid-3" : "grid" u-gap-lg u-items-start` ``
  - [`DietDiary.tsx:199`](frontend/src/components/diet/DietDiary.tsx#L199) — `` `showAddForm ? "grid grid-2" : "" u-gap-lg u-items-start` ``
  - [`PantryPage.tsx:234`](frontend/src/pages/PantryPage.tsx#L234) — idem
- [x] **Fix:** `` className={`${showAddForm ? "grid grid-2" : ""} u-gap-lg u-items-start`} ``. Impacto visual real (layout em grid não ativa). **Type-check NÃO pega** (string válida) → exige teste de render (ver R9-QA).

### 🟡 R9-F3 — Tipagem `any` em estado de dados
- [x] **(✅ feito na R9-F3)** [`WeeklyMealPlan.tsx:42`](frontend/src/components/diet/WeeklyMealPlan.tsx#L42) `useState<any[]>([])` para a lista de compras inteligente — criar tipo (`PlannerShoppingItem`) em `types.ts` e tipar os campos consumidos (`name`/`needed`/`required`/`inStock`/`unit`/`estimatedCost`).

## 🎨 Otimizador de Performance UI
### 🟡 R9-F2 — Classes utilitárias hiper-específicas = inline-style disfarçado (smell da migração)
- [x] ✅ **DECIDIDO/ENCERRADO na R16:** a inspeção achou DEZENAS (não 9) de classes `u-*` de valor único. **Decisão do dono/executor: manter as VIVAS como estão** (reverter re-tocaria dezenas de arquivos já auditados, risco tipo R9-F1, sem ganho). Ação segura tomada: removida a CSS MORTA do banner removido na R14 (`.status-pill*`, `@keyframes sync-pulse` duplicados, 6 `u-*` do banner).
### 🟡 R9-F4 — Recálculo sem memoização em render
- [x] **(✅ feito na R9-F4 — Map+useMemo)** [`WeeklyMealPlan.tsx`](frontend/src/components/diet/WeeklyMealPlan.tsx#L46): `getDayMacros` faz `recipes.find(...)` dentro de `reduce` dentro do `map` de 7 dias = O(7 × entries × recipes) a cada render; `entriesByDay` (l.60) e `DAYS_OF_WEEK`/`MEAL_TYPES` recriados sempre. `useMemo` p/ `entriesByDay` + um `Map<titleLower, Recipe>` p/ lookup O(1). Verificar mesmo padrão em `DietDiary.tsx`.

## 🧪 Engenheiro de Qualidade QA
### 🧪 R9-QA — Componentes de feature sem teste de render
- [x] **(✅ feito na R9-QA — `WeeklyMealPlan.test.tsx`)** `WeeklyMealPlan`/`DietDiary`/`PantryPage` não têm teste. Um simples render-test (RTL) pegaria o R9-F1 (assertar que o container tem a classe `grid`). Adicionar ao corrigir.

## ⚙️🛠️ Backend / 🗄️ DB / 🛡️ Segurança
- Nenhuma anomalia detectada nesta área (fatia puramente de apresentação React; sem backend/DB/secrets envolvidos. `any[]` é type-safety, não injeção).

## 📌 Ordem recomendada (Rodada 9)
`R9-F1 (bug visual 🔴 primeiro) → R9-QA (teste que trava o bug) → R9-F4 (perf) → R9-F3 (tipagem) → R9-F2 (decisão de smell de CSS)`.

> **Nota de escopo:** revisitar `WeeklyMealPlan`/`DietDiary`/`PantryPage` é legítimo porque o achado R9-F1 é **regressão direta** da migração R5-F1/R6-F1 (critério acordado: só re-varrer área antiga se houver quebra de contrato). Demais telas de feature (recipes/settings) só entram se a mesma regressão aparecer no grep.

### ✅ Rodada 9 — IMPLEMENTADA E VERIFICADA 2026-06-20
- **R9-F1 ✅** — `${}` adicionado nas 3 classNames ([WeeklyMealPlan.tsx:156](frontend/src/components/diet/WeeklyMealPlan.tsx#L156), [DietDiary.tsx:199](frontend/src/components/diet/DietDiary.tsx#L199), [PantryPage.tsx:234](frontend/src/pages/PantryPage.tsx#L234)) — grid volta a aplicar.
- **R9-QA ✅** — [WeeklyMealPlan.test.tsx](frontend/src/components/diet/__tests__/WeeklyMealPlan.test.tsx): assert `.grid` no container + ausência do token literal `showAddPlanForm ?`. Trava a regressão (type-check não pegava). +2 testes.
- **R9-F4 ✅** — `recipeByTitle` (`Map` via `useMemo`) substitui `recipes.find` por lookup O(1); `entriesByDay` em `useMemo`. `DietDiary` verificado: o `recipes.find` lá está em **event handler** (`handleConsumePlanned`), não no render → sem ação.
- **R9-F3 ✅** — novo `PlannerShoppingItem` em [responses.ts](frontend/src/types/responses.ts) (espelha `ShoppingListPredictionDto`); `mealPlanApi.getShoppingList` e o estado deixam de ser `any[]`.
- **R9-F2 ⏸️ DEFERIDO (decisão de escopo):** as 9 classes `u-*` >40 chars são single-use (1–3 usos) espalhadas por settings/recipes/shopping/diet. Um fix completo (reverter p/ inline OU promover a tokens semânticos) re-tocaria arquivos já auditados **sem quebra de contrato** — viola a regra de escopo acordada. É *smell* cosmético (funciona), não bug. **Pendente decisão do dono:** (a) reverter single-use p/ inline; (b) criar tokens semânticos (`.card-gradient-violet`, `.grid-cards`); (c) aceitar como está. Tratar em rodada dedicada só de CSS.
- **Verificado:** frontend `tsc -p tsconfig.json` exit 0 + jest **113/113** ✅ (era 111, +2). Backend não afetado.

---

# 🔁 Rodada 10 — `MacronutrientEngine` (lookup de nutrição) — fatia NOVA (✅ IMPLEMENTADA E VERIFICADA, commit `f62a9ec`) 2026-06-20

> Fatia backend nunca auditada: [`MacronutrientEngine.cs`](backend/Services/Implementations/MacronutrientEngine.cs) (347 linhas, **zero testes**) — orquestra a cadeia de lookup de nutrição: catálogo local (EF) → catálogo global (repo) → Open Food Facts (HTTP) → ingrediente genérico → fallback zerado. Varredura: arquivo integral + checagem de índices no `AppDbContext`. Nenhum 🔴; cluster de robustez/correção.
>
> **✅ STATUS: IMPLEMENTADA E VERIFICADA 2026-06-20** — engine refatorado para Chain of Responsibility (`INutritionProvider`: Local→Global→OFF→Genérico, ordenados por `Order` 10/20/30/40); engine virou orquestrador fino. Backend `dotnet test` **439/439** ✅ (era 437, +2 testes do engine). Working tree NÃO commitado.
> - **R10-B1 ✅** — `barcode` validado por regex `^\d{8,14}$` (senão `Uri.EscapeDataString`) + client nomeado `"OpenFoodFacts"` `Timeout=15s` + `User-Agent` ([OpenFoodFactsProvider.cs:43](backend/Services/Implementations/NutritionProviders/OpenFoodFactsProvider.cs#L43), [DependencyInjectionExtensions.cs:85](backend/Architecture/DependencyInjectionExtensions.cs#L85)); `CancellationToken` propagado na cadeia.
> - **R10-B2 ✅ (parcial → ver R11-B1)** — writes de cache local (`CommercialProducts`) em `try/catch (DbUpdateException)` nos providers Global/OFF. **Resíduo:** o write do `GlobalProduct` em `CrowdsourceProductAsync` segue FORA do try/catch.
> - **R10-B3 ✅** — buscas por nome via `EF.Functions.ILike` (case-insensitive) nos providers Local e Genérico.
> - **R10-B4 ✅** — God service quebrado em 4 providers + `INutritionProvider`.
> - **R10-B5 ✅ (resolvido por verificação)** — unidade canônica do sódio = **mg**; seed `BaseIngredient` em mg, OFF converte g→mg, `Macros.Sodium` documentado `// em mg`. Consistente. Doc residual → R11-D2.
> - **R10-QA ✅ (parcial → ver R11-QA)** — `MacronutrientEngineTests` cobre ordem/fallback; **faltam** testes dos providers em si.

## 🛡️ Especialista em Segurança
### R10-B1 🟡 — `barcode` concatenado na URL do Open Food Facts sem validação/encode + HttpClient sem timeout
- [x] [`MacronutrientEngine.cs:239`](backend/Services/Implementations/MacronutrientEngine.cs#L239) interpola `barcode` cru na URL (`.../product/{barcode}.json`) — barcode vem de OCR/scan (entrada do usuário); caracteres como `/`/`?`/`..` alteram o path (path injection). E [`:237`](backend/Services/Implementations/MacronutrientEngine.cs#L237) usa `CreateClient()` **default sem timeout** (100s) e **sem `CancellationToken`** → request externa pode travar (inconsistente com o client "Gemini" que ganhou 30s no R7-B1).
- [x] **Fix (✅ R10):** validar barcode (regex `^[0-9]{8,14}$`) e/ou `Uri.EscapeDataString(barcode)`; usar `HttpClient` nomeado com `Timeout`; propagar `CancellationToken` nas assinaturas públicas. _Resíduos descobertos pelo agente → R11-S2 (regex só encoda) e R11-S4 (token não chega do controller)._

## 🛠️ Inspetor de Código C# / ⚙️ Arquiteto Backend
### R10-B2 🟡 — CQS quebrado + `DbUpdateException` não tratada na corrida de cache
- [x] `LookupNutritionAsync` é semanticamente uma leitura mas **grava** no banco (cacheia em `CommercialProducts`): [`:89-90`](backend/Services/Implementations/MacronutrientEngine.cs#L89) (global), [`:121-122`](backend/Services/Implementations/MacronutrientEngine.cs#L121) (OFF). Como `Barcode` tem índice único, duas requests concorrentes do mesmo barcode → a 2ª `SaveChangesAsync` lança `DbUpdateException`. O path global está dentro de `try/catch` (l.108), mas o **path OFF (l.121-122) NÃO** e o `CrowdsourceProductAsync` (l.229) também não → 500 sob corrida.
- [x] **Fix (✅ R10 parcial):** writes de cache dos providers Global/OFF agora em try/catch (degradam). _Resíduo: o catch do crowdsource ficou vazio/sem log → reanalisado em R11-B1 (o agente refutou a parte de "fora da transação")._
### R10-B4 🟢 — God service / SRP (refator maior, decisão)
- [x] **(✅ R10)** 347 linhas misturam catálogo local + global + cliente HTTP externo + escrita de cache + mapeamento → decompostas em **Chain of Responsibility** de provedores (`INutritionProvider`: Local=10, Global=20, OpenFoodFacts=30, GenericFallback=40); engine virou orquestrador fino.

## 🗄️ Especialista em Banco de Dados
### R10-B3 🟡 — Buscas `Contains` reversas, case-sensitive e em loop
- [x] [`:51`](backend/Services/Implementations/MacronutrientEngine.cs#L51) e [`:59`](backend/Services/Implementations/MacronutrientEngine.cs#L59): `p.Name.Contains(x) || x.Contains(p.Name)` → `LIKE '%...%'` (sem índice) e `BaseIngredient.Name` **não é `citext`** nem gravado em lowercase → comparação case-sensitive no Postgres pode **perder matches** (o `normalizedName` é minúsculo, o seed não). [`:131-136`](backend/Services/Implementations/MacronutrientEngine.cs#L131): loop palavra-a-palavra dispara **N queries** (uma por palavra).
- [x] **Fix (✅ R10 parcial):** comparações por nome migradas para `EF.Functions.ILike` (case-insensitive). _Resíduo: o loop palavra-a-palavra + wildcard-à-esquerda (seq scan) seguem → reanalisados em R11-D3._
### R10-B5 🟢 — Unidade de `Sodium` inconsistente entre fontes
- [x] **(✅ R10 — resolvido por verificação)** [`:288`](backend/Services/Implementations/MacronutrientEngine.cs#L288) converte sódio g→mg **só** no path OFF; demais fontes gravam o valor cru. → Verificado: unidade canônica = **mg**, seed `BaseIngredient` em mg, OFF converte g→mg, `Macros.Sodium // em mg`. **Consistente.** Doc residual → R11-D2.

## 🧪 Engenheiro de Qualidade QA
### R10-QA 🧪 — `MacronutrientEngine` sem nenhum teste
- [x] **(✅ R10 parcial)** `MacronutrientEngineTests` cobre a **ordem da cadeia** + fallback (2 testes, com mocks de `INutritionProvider`). _Resíduo: os providers concretos (parse OFF + sódio g→mg) e o `CrowdsourceProductAsync` seguem sem teste → R11-QA._

## ⚛️🎨 Frontend
- Nenhuma anomalia detectada nesta área (fatia puramente backend).

## 📌 Ordem recomendada (Rodada 10)
`R10-B1 (segurança/timeout 🛡️) → R10-B2 (CQS/race) → R10-B3 (DB/case) → R10-QA (cobertura) → R10-B5 (unidade) → R10-B4 (refator estrutural — decisão)`.

> **Escopo:** fatia nova e isolada (`MacronutrientEngine`); sem revisitar áreas antigas (nenhuma quebra de contrato encontrada). `system-admin` fora de escopo. **Após implementar+verificar verde → commit & push** (regra acordada 2026-06-20).

---

# 🔁 Rodada 11 — Robustez do catálogo de nutrição + fechamento da padronização de unidades (PLANEJADA, não implementada) 2026-06-20

> Resíduos diretos da Rodada 10 (catch silencioso, cobertura dos providers, fallback morto) + achados NOVOS de uma auditoria por **2 subagentes reais** (Backend/DB e Segurança/QA) + o pedido do dono de **padronizar medidas físicas em unidades base (Sólidos em G, Líquidos em ML; sódio em mg)**. R10 já commitada (`f62a9ec`); este plano commitado em `8182486`. `system-admin` fora de escopo.

## 🗄️ Especialista em Banco de Dados
### R11-D1 🟡 — `GlobalProduct.Barcode` SEM índice único → duplicatas + corrida
- [x] [`AppDbContext.cs:65`](backend/Repositories/AppDbContext.cs#L65) só registra `.Version` para `GlobalProduct`; **não há** `HasIndex(gp => gp.Barcode).IsUnique()` (contraste com `CommercialProduct.Barcode` único em [`:45-47`](backend/Repositories/AppDbContext.cs#L45)). O catálogo global é logicamente chaveado por barcode (`FindOneAsync(gp => gp.Barcode == barcode)` em [GlobalCatalogProvider.cs:40](backend/Services/Implementations/NutritionProviders/GlobalCatalogProvider.cs#L40) e [MacronutrientEngine.cs:67](backend/Services/Implementations/MacronutrientEngine.cs#L67)) → sem unicidade, dois crowdsource concorrentes do mesmo barcode criam **linhas globais duplicadas** e o `FindOneAsync` passa a devolver uma arbitrária.
- [x] **Fix (✅ R11):** `HasIndex(gp => gp.Barcode).IsUnique()` em [`AppDbContext.cs:66`](backend/Repositories/AppDbContext.cs#L66) + **migração consolidada regenerada** (`20260619213518_InitialCreate` apagada → `20260620191607_InitialCreate` com o índice). Seed não popula `GlobalProduct` (sem duplicatas pré-existentes).

## 🛠️ Inspetor de Código C# / ⚙️ Arquiteto Backend
### R11-B1 🟡 — `CrowdsourceProductAsync`: catch silencioso mascara falha de persistência (premissa original REFUTADA pelo agente)
- [x] **Correção do diagnóstico (verificada):** `SqlRepository.CreateAsync` só faz `AddAsync` (NÃO chama `SaveChanges`); engine e repo compartilham o MESMO `AppDbContext` Scoped, logo o único `SaveChangesAsync` ([`:116`](backend/Services/Implementations/MacronutrientEngine.cs#L116), dentro do try) persiste global+local **atomicamente**. NÃO há "write fora da transação" — o risco original do plano não procede.
- [x] **Problema real:** o `catch (DbUpdateException)` de [`:118-120`](backend/Services/Implementations/MacronutrientEngine.cs#L118) é **vazio e não loga** (diverge dos providers que fazem `LogWarning`) e o método retorna o `localProduct` em memória ([`:123`](backend/Services/Implementations/MacronutrientEngine.cs#L123)) como se tivesse persistido → **falso-sucesso silencioso**. O engine sequer injeta `ILogger`.
- [x] **Fix (✅ R11):** `ILogger<MacronutrientEngine>` injetado; o catch agora faz `LogError(ex, ...)` **e `throw;`** ([`MacronutrientEngine.cs:123-126`](backend/Services/Implementations/MacronutrientEngine.cs#L123)) — fim do falso-sucesso (a exceção propaga ao invés de devolver produto não persistido). _Resíduo: padronização via `IUnitOfWork` (`EfUnitOfWork` registrado mas o engine ainda chama `SaveChangesAsync` direto) → R12-B1._

### R11-B2 🟢 — Fallback zerado do engine é código morto/duplicado (decisão)
- [x] [`MacronutrientEngine.cs:43-57`](backend/Services/Implementations/MacronutrientEngine.cs#L43) nunca executa em produção: o `GenericFallbackProvider` (Order 40, último) **sempre** retorna DTO não-nulo (fallback zerado em [GenericFallbackProvider.cs:56-69](backend/Services/Implementations/NutritionProviders/GenericFallbackProvider.cs#L56)). O bloco do engine duplica esse DTO.
- [x] **Decisão tomada (✅ R11 — opção a):** mantido como *safety-net* defensivo, agora **documentado** ([`MacronutrientEngine.cs:47-49`](backend/Services/Implementations/MacronutrientEngine.cs#L47): "se chegou aqui é porque o `GenericFallbackProvider` falhou ou não estava registrado… garantimos um retorno base"). Cobre coleção de providers vazia/mal-configurada (exercido por `ShouldReturnFallbackIfAllProvidersFail`). Sem bug.

## 🧪 Engenheiro de Qualidade QA
### R11-QA 🧪 — Providers sem cobertura (resíduo do R10-QA)
- [x] **✅ R11 PARCIAL (P0 OFF):** `OpenFoodFactsProviderTests` criado ([OpenFoodFactsProviderTests.cs](backend/Tests/Services/Implementations/OpenFoodFactsProviderTests.cs)) — 3 testes com `Mock<HttpMessageHandler>` + `AppDbContext` InMemory: `ValidProduct_ConvertsSodiumCorrectly` (0.45g→450mg, parse completo), `Status0_ReturnsNull`, `HttpError_ReturnsNull`. **442/442** verde (era 439, +3).
  - [x] **P0 `OpenFoodFactsProvider`**: parse do JSON + **conversão sódio g→mg** ([:84-88](backend/Services/Implementations/NutritionProviders/OpenFoodFactsProvider.cs#L84)) ✅; `status != 1` → null ✅; HTTP 4xx/5xx → null ✅. _Resíduo: sem `product` → null, nutriments ausentes → zeros, exceção de rede → null, cache + `DbUpdateException` engolida → R12-QA._
  - [x] ✅ **FECHADO na R12-QA:** `CrowdsourceProductAsync` + validador `CrowdsourceProductRequestValidator` cobertos.
  - [x] ✅ **FECHADO na R12-QA:** `GenericFallbackProvider` coberto.
  - [x] ✅ **FECHADO na R12-QA:** `LocalCatalogProvider` coberto.
  - [x] ✅ **FECHADO na R12-QA:** `GlobalCatalogProvider` + `OpenFoodFactsProvider` cobertos (UnitTests subiu 442→464 na R12).

## 🗄️🛠️ Padronização de Unidades (pedido do dono)
### R11-D2 🟢 — Documentar/garantir unidades base (Sólidos=G, Líquidos=ML, Sódio=mg) + tabela de conversões
- [x] **Verificado:** base já consistente — macros por **100g/100ml**, sódio em **mg** em todas as fontes (seed, OFF g→mg, Crowdsource via `Macros`). `UnitConverterService` já normaliza `kg→g`/`l→ml` (fator 1000) e culinárias→métrico.
- [x] **Ação (✅ R11 — doc no DTO):** todos os 6 campos de `ProductNutritionDto` agora têm `<summary>` documentando a base 100g/100ml e **`Sodium` em mg** ([ProductNutritionDto.cs:8-25](backend/DTOs/Responses/ProductNutritionDto.cs#L8)). _Resíduo: a seção de referência no `README` (base canônica + tabela de conversões) ainda não foi escrita → R12-D2._
- [x] **Decisão tomada (✅ R11):** **NÃO** injetar `UnitConverterService` no engine. Os providers retornam macros já por 100g/ml; conversão porção→base é responsabilidade separada do `UnitConverterService` no consumo (receita/diário). Misturar na cadeia não traz ganho. Decisão registrada.

## 🛡️ Especialista em Segurança (achados NOVOS — verificados por agente; R10 não trouxe defesa de input no caminho de escrita)
### R11-S1 🔴 — `Crowdsource` sem validação → envenenamento do catálogo compartilhado
- [x] **NÃO existia `CrowdsourceProductRequestValidator`** (confirmado — só `[Required]` no DTO). `PantryController.Crowdsource` ([:259](backend/Controllers/PantryController.cs#L259)) grava macros do usuário direto em `GlobalProduct`+`CommercialProduct`, servidos a TODA a família via cache. Aceitava `Calories=-999999`, `Sodium=1e308`, etc. `GlobalProduct` **não tinha `[MaxLength]`** → strings ilimitadas no Postgres.
- [x] **Fix (✅ R11):** [`CrowdsourceProductRequestValidator`](backend/Validators/CrowdsourceProductRequestValidator.cs) (FluentValidation): `Barcode ^\d{8,14}$`, `Name`/`Brand` `NotEmpty`+`MaximumLength(200)`, macros `>= 0` com tetos (Calorias 10000, demais 1000, Sódio 100000). Registrado via `AddValidatorsFromAssemblyContaining<Program>` e disparado pelo `ValidationFilterAttribute` global ([Program.cs:62](backend/Program.cs#L62)) → 400 automático. `[MaxLength]` adicionado em `GlobalProduct.Barcode(50)`/`Brand(200)`/`Name(200)` ([GlobalProduct.cs:14-21](backend/Models/GlobalProduct.cs#L14)).
### R11-S2 🟡 — `OpenFoodFactsProvider`: regex de barcode só "encoda", não rejeita
- [x] ✅ **FECHADO na R12-S1:** OFF retorna `null` quando o barcode não casa `^\d{8,14}$` (rejeita em vez de encodar e prosseguir).
### R11-S3 🟡 — Resposta do OFF sem limite de tamanho (DoS de memória)
- [x] ✅ **FECHADO na R12-S2:** `MaxResponseContentBufferSize = 2 MB` no registro do HttpClient "OpenFoodFacts" (`DependencyInjectionExtensions.cs:108`).
### R11-S4 🟡 — `CancellationToken` não propagado em `lookup-nutrition`/`crowdsource`
- [x] ✅ **FECHADO na R12-S3:** `CancellationToken` adicionado às actions `LookupNutrition`/`Crowdsource` do `PantryController` e repassado ao engine.
### R11-S5 🟡 — Sobrescrita cross-família no crowdsource (decisão)
- [x] ✅ **DECIDIDO na R12-S4** (registrado como decisão consciente sobre sobrescrita cross-família de macros de barcode existente).

## 🛠️⚙️🗄️ Achados estruturais NOVOS (Backend & Banco — verificados por agente)
### R11-B3 🟡 — `AppDbContext` Scoped compartilhado entre todos os providers + engine
- [x] ✅ **FECHADO na R12-B2:** cache-write usa `IDbContextFactory<AppDbContext>` (DbContext efêmero), isolando o flush do ChangeTracker compartilhado.
### R11-B4 🟡 — Mapeamento `Macros`↔`CommercialProduct`↔DTO duplicado em 4 lugares
- [x] ✅ **FECHADO na R12-B3:** mapper/extension compartilhado + capitalização de `Name` consistente entre providers.
### R11-D3 🟡 — Busca por nome: N+1 (loop por palavra) + `ILike '%x%'` sem índice (seq scan)
- [x] ✅ **FECHADO na R12-D1:** busca por nome consolidada (fim do N+1 por palavra) + índice trigram `pg_trgm` GIN em `BaseIngredient.Name`.
### R11-B5 🟢 — `Source` strings inconsistentes + comentários "SQLite" obsoletos
- [x] ✅ **FECHADO na R12-D2/N1:** `Source` padronizado (consts) + comentários/docstrings atualizados (fim do resíduo "SQLite Local").

## ⚛️🎨 Frontend
- Nenhuma anomalia detectada nesta área (fatia backend/dados).

## 📌 Ordem recomendada (Rodada 11)
`R11-S1 (validação 🔴) → R11-D1 (índice único) → R11-S2/S3/S4 (hardening OFF + cancel) → R11-B1 (log/UoW) → R11-D3 (N+1/índice) → R11-B3/B4 (DbContext/mapper) → R11-QA (cobertura) → R11-D2/B5/S5/B2 (doc/decisões)`.

> **Escopo:** resíduos da R10 + padronização de unidades, tudo na fatia de nutrição (sem revisitar áreas antigas). **Após implementar+verificar verde → commit & push** — R10 e R11 podem ir em commits separados (`refactor: Rodada 10 — ...` / `refactor: Rodada 11 — ...`).

### ✅ Rodada 11 — IMPLEMENTADA PARCIALMENTE E VERIFICADA 2026-06-20 (working tree, NÃO commitado)
> O dono implementou o **topo de prioridade** (validação 🔴 + índice único + log/throw + doc de unidades + 1ª fatia de cobertura). O **cluster de hardening do OFF e os refators estruturais ficaram para a Rodada 12.** Backend `dotnet test` **442/442** ✅ (era 439, +3 do `OpenFoodFactsProviderTests`). Frontend não afetado.

**Feitos (✅):**
- **R11-S1 🔴 ✅** — `CrowdsourceProductRequestValidator` (regex barcode + tetos de macros + `MaximumLength`) + `[MaxLength]` em `GlobalProduct`; efetivo via `ValidationFilterAttribute` global → 400 automático. Fim do envenenamento do catálogo compartilhado.
- **R11-D1 ✅** — `HasIndex(gp => gp.Barcode).IsUnique()` + migração consolidada **regenerada** (`20260619213518` → `20260620191607`).
- **R11-B1 ✅** — `ILogger<MacronutrientEngine>` injetado; catch do crowdsource agora **loga e relança** (fim do falso-sucesso). _UoW padronizado fica p/ R12-B1._
- **R11-B2 ✅ (decisão a)** — fallback do engine mantido como *safety-net* documentado.
- **R11-D2 ✅ (parcial)** — `ProductNutritionDto` documenta base 100g/100ml + sódio em mg nos 6 campos. _Seção do README fica p/ R12-D2._
- **R11-QA ✅ (parcial)** — `OpenFoodFactsProviderTests` (3 casos P0). _Demais providers + `CrowdsourceProductAsync` + casos restantes do OFF → R12-QA._

**Não feitos (→ Rodada 12):** R11-S2 (regex OFF só encoda), R11-S3 (sem `MaxResponseContentBufferSize`), R11-S4 (`CancellationToken` ausente nas actions do `PantryController`), R11-S5 (sobrescrita cross-família — decisão), R11-B3 (`IDbContextFactory`), R11-B4 (mapper compartilhado / capitalização), R11-D3 (N+1 + índice trigram), R11-B5 (`Source` consts/enum + comentários "SQLite").

---

# 🔁 Rodada 12 — Hardening final do catálogo de nutrição (resíduos da R11) + correção de dívida das rodadas anteriores — PLANEJADA (não implementada) 2026-06-20

> Fatia: os 8 resíduos da Rodada 11 (hardening de nutrição) **+ um achado NOVO da re-auditoria por agentes** (R12-Q0 🔴). Continuação direta da fatia de nutrição (sem revisitar áreas antigas), exceto o R12-Q0 que é dívida de build legítima de trazer à tona. `system-admin` fora de escopo.
>
> **Pré-condição (estado pós-R11 no working tree):** validator + índice único + log/throw + doc de unidades + `OpenFoodFactsProviderTests` (3 testes) já presentes; backend (projeto **UnitTests**) **442/442** verde.

## 🔎 Re-auditoria por agentes (2026-06-20) — "auditar a auditoria"
> A pedido do dono, 3 esquadrões (Backend/Segurança, Banco/Arquitetura, Frontend/QA) verificaram se os itens marcados ✅ nas Rodadas 2–11 estão **de fato** implementados e corretos no código atual. **Resultado: 21 de 22 claims CONFIRMADOS fiéis** (R3-B1/B2/B4, R4-S1, R5-S1/S2, R6-D1, R7-B1/B2, R10-B1/B3, R11-S1/D1/B1; R2-D1 citext, R2-Q0 ISuperAdminPolicy; R9-F1/F3/F4/QA, R2-F1, R6-F1). O grep amplo do R9-F1 **não achou irmãos** do bug de `className` em nenhuma outra tela. A migração consolidada do R11-D1 foi verificada linha-a-linha: o índice único `IX_GlobalProducts_Barcode` está **realmente** na migração (`20260620191607_InitialCreate.cs:408-412`, `unique:true`), no snapshot e no `AppDbContext` — sem bug silencioso. **Nenhum ✅ era mentiroso.** Resíduos R11 abertos (S2/S3/S4/B3/B4) confirmados honestamente marcados `[ ]`.
> **➡️ Único achado novo:** o projeto de **testes de integração** quebrou e nunca foi pego porque o Comitê só rodava o projeto UnitTests → **R12-Q0**.

## 🔴 Bloqueante — Dívida de build de rodadas anteriores (achado da re-auditoria)
### R12-Q0 🔴 — `HomeSync.Api.IntegrationTests` NÃO COMPILA (regressão silenciosa das Rodadas 1/2)
- [x] **Achado:** `dotnet build backend/Tests/Integration/HomeSync.Api.IntegrationTests.csproj` **FALHA** com 4× `CS7036`. O `AuthIntegrationTests.cs` usa a **API antiga** que as Rodadas 1/2 mudaram e nunca foram propagadas a este projeto:
  - [`AuthIntegrationTests.cs:27,122`](backend/Tests/Integration/AuthIntegrationTests.cs#L27) — `new CreateUserCommandHandler(repo)` mas o ctor agora exige `(IRepository<User>, ISuperAdminPolicy, IMediatorBus)` (**R2-Q0**).
  - [`AuthIntegrationTests.cs:35,123`](backend/Tests/Integration/AuthIntegrationTests.cs#L35) — `new CreateUserCommand(user)` mas o command agora recebe primitivos `(string Email, string Name, string PasswordHash, string? FamilyId)` (**G1/Rodada 1**).
- [x] **Por que passou despercebido:** o fluxo do Comitê sempre roda **só** `Tests/HomeSync.Api.UnitTests.csproj` (442 verdes). O projeto de integração (`AuthIntegrationTests`, `PantryIntegrationTests`, `RecipeIntegrationTests`, `ShoppingIntegrationTests` — **~23 testes**) ficou fora da verificação → o build quebrado dos próprios refatores G1/R2-Q0 nunca apareceu. **Lição:** R2-Q0 foi marcado ✅ corrigindo o projeto UnitTests, mas a mesma assinatura quebrou o IntegrationTests, não auditado.
- [x] **Fix:** atualizar `AuthIntegrationTests.cs` para as assinaturas atuais — instanciar `CreateUserCommandHandler` com um `ISuperAdminPolicy` (real ou fake) + `IMediatorBus`, e construir `CreateUserCommand` com os primitivos `(Email, Name, PasswordHash, FamilyId)`. Conferir os demais arquivos de integração após o fix. **Verificação obrigatória:** `dotnet build` do projeto Integration **verde** e, se a infra permitir (`IntegrationTestFixture`), `dotnet test` rodando os ~23. Avaliar **incluir o projeto Integration na rotina de verificação** do Comitê daqui em diante (build, no mínimo).

## 🛡️ Especialista em Segurança
### R12-S1 🟡 — `OpenFoodFactsProvider`: regex de barcode só "encoda", não rejeita (resíduo R11-S2)
- [x] [`OpenFoodFactsProvider.cs:43-46`](backend/Services/Implementations/NutritionProviders/OpenFoodFactsProvider.cs#L43): quando o barcode **não** casa `^\d{8,14}$`, o código faz `barcode = Uri.EscapeDataString(barcode)` e **prossegue** com a chamada HTTP — qualquer string ainda dispara request a um host externo. Host é fixo (sem SSRF clássico), mas a intenção de validação do R10-B1 não é cumprida.
- [x] **Fix:** trocar o `EscapeDataString` por `return null;` no ramo do `!IsMatch` (rejeitar barcode malformado em vez de encodar). Atualizar/abrir teste `InvalidBarcode_ReturnsNull` (caso de cobertura).

### R12-S2 🟡 — Resposta do OFF sem limite de tamanho (DoS de memória) (resíduo R11-S3)
- [x] [`OpenFoodFactsProvider.cs:54`](backend/Services/Implementations/NutritionProviders/OpenFoodFactsProvider.cs#L54) faz `ReadAsStringAsync` sem teto de bytes; o `Timeout=15s` limita tempo, não tamanho — uma resposta gigante materializa string enorme em memória.
- [x] **Fix:** definir `client.MaxResponseContentBufferSize = ~2 MB` no registro do `HttpClient` nomeado `"OpenFoodFacts"` ([DependencyInjectionExtensions.cs:85](backend/Architecture/DependencyInjectionExtensions.cs#L85)). Tratar a exceção de buffer estourado como resposta inválida → `null` (degrada).

### R12-S3 🟡 — `CancellationToken` não chega às actions de nutrição (resíduo R11-S4)
- [x] [`PantryController.LookupNutrition`](backend/Controllers/PantryController.cs#L245) e [`Crowdsource`](backend/Controllers/PantryController.cs#L259) **não declaram** `CancellationToken` e chamam o engine com o `default` → o suporte a cancelamento do R10-B1 fica **inerte** nesses 2 endpoints (só os de OCR propagam). Confirmado no diff da R11 (actions inalteradas).
- [x] **Fix:** adicionar `CancellationToken cancellationToken` às 2 actions e repassar a `LookupNutritionAsync`/`CrowdsourceProductAsync`. (O engine e os providers já aceitam o token na assinatura — é só ligar a ponta do controller.)

### R12-S4 🟡 — Sobrescrita cross-família no crowdsource (decisão) (resíduo R11-S5)
- [x] [`MacronutrientEngine.cs:101-112`](backend/Services/Implementations/MacronutrientEngine.cs#L101): qualquer usuário autenticado pode **sobrescrever** os macros de um barcode global já existente (dado compartilhado entre famílias); `CreatedByProfileId` é só auditoria.
- [x] **Decisão a registrar:** (a) **só create** — manter o 1º cadastro, ignorar updates de barcode existente (mais simples e seguro); (b) exigir privilégio/idade do registro para permitir update; (c) aceitar conscientemente a sobrescrita aberta. **Recomendação:** (a). Documentar a escolha; só virar código se for (a)/(b).

## 🛠️ Inspetor de Código C# / ⚙️ Arquiteto Backend
### R12-B1 🟡 — Padronizar persistência do engine via `IUnitOfWork` (resíduo do R11-B1)
- [x] O engine chama `_dbContext.SaveChangesAsync` direto, enquanto o resto do app usa `EfUnitOfWork` (registrado). O R11 fechou o falso-sucesso (log+throw), mas a inconsistência arquitetural permanece.
- [x] **Fix:** injetar `IUnitOfWork` no engine e trocar `SaveChangesAsync` direto por `CommitAsync` (ou equivalente), mantendo a atomicidade já verificada (mesmo DbContext Scoped). Sem mudança de comportamento — só consistência de padrão.

### R12-B2 🟡 — `AppDbContext` Scoped compartilhado entre os 4 providers + engine (resíduo R11-B3)
- [x] Os 4 providers e o engine recebem o MESMO `AppDbContext` Scoped ([DependencyInjectionExtensions.cs:101-106](backend/Architecture/DependencyInjectionExtensions.cs#L101)). Um `SaveChangesAsync` de um provider faz flush de TODO o ChangeTracker (entidades de outro provider/controller) — funciona hoje por sorte (quem escreve retorna logo), mas é frágil.
- [x] **Fix:** usar `IDbContextFactory<AppDbContext>` para um DbContext efêmero **só no cache-write** dos providers/crowdsource, ou centralizar a persistência fora dos providers. Avaliar custo/benefício vs. R12-B1 (UoW) — podem convergir.

### R12-B3 🟡 — Mapeamento `Macros`↔`CommercialProduct`↔DTO duplicado em 4 lugares (resíduo R11-B4)
- [x] Mesmo bloco de atribuição em [LocalCatalogProvider.cs:61-95](backend/Services/Implementations/NutritionProviders/LocalCatalogProvider.cs#L61), [GlobalCatalogProvider.cs:46-81](backend/Services/Implementations/NutritionProviders/GlobalCatalogProvider.cs#L46), [OpenFoodFactsProvider.cs:91-128](backend/Services/Implementations/NutritionProviders/OpenFoodFactsProvider.cs#L91) e [MacronutrientEngine.cs:87-110](backend/Services/Implementations/MacronutrientEngine.cs#L87). **Divergência real:** Local/OFF gravam `Name` em **lowercase** (`ToLowerInvariant()`) mas Global retorna o original → capitalização inconsistente na UX; cache de Global/OFF não seta `BaseIngredientId`.
- [x] **Fix:** extrair um mapper/extension compartilhado (`Macros`→`CommercialProduct`/`ProductNutritionDto`); padronizar a capitalização do `Name` (decidir: preservar original vs. normalizar) em um único ponto.

## 🗄️ Especialista em Banco de Dados
### R12-D1 🟡 — Busca por nome: N+1 (loop por palavra) + `ILike '%x%'` sem índice (resíduo R11-D3)
- [x] [`GenericFallbackProvider.cs:28-33`](backend/Services/Implementations/NutritionProviders/GenericFallbackProvider.cs#L28) faz **uma query por palavra** do nome; todos os `ILike '%termo%'` ([LocalCatalogProvider.cs:42,50](backend/Services/Implementations/NutritionProviders/LocalCatalogProvider.cs#L42), [GenericFallbackProvider.cs:33](backend/Services/Implementations/NutritionProviders/GenericFallbackProvider.cs#L33)) têm wildcard à esquerda → não usam índice → **seq scan**.
- [x] **Fix:** consolidar o loop em **1 query** (`words.Any(w => EF.Functions.ILike(...))`); avaliar índice **trigram `pg_trgm` GIN** em `BaseIngredient.Name` para busca por substring (extensão + migração incremental, no mesmo padrão do `citext`).

### R12-D2 🟢 — Seção de unidades-base no README (resíduo do R11-D2)
- [x] O DTO já documenta as unidades (R11), mas falta a **referência no `README`**: base canônica **100g (sólido) / 100ml (líquido)**, **sódio em mg**, tabela de conversões (`1L=1000ml`, `1kg=1000g`) e a orientação de que o catálogo global grava sempre na base.
- [x] **Fix:** adicionar a seção ao `README` (doc apenas — sem código).

## 🧪 Engenheiro de Qualidade QA
### R12-QA 🧪 — Completar cobertura dos providers (resíduo do R11-QA)
- [x] `OpenFoodFactsProvider` (casos faltantes): sem `product` → null; nutriments ausentes → zeros; exceção de rede → null; cache + `DbUpdateException` engolida ainda retorna DTO; (após R12-S1) barcode inválido → null.
- [x] `CrowdsourceProductAsync`: barcode vazio → `ArgumentException`; cria global quando inexistente (`CreatedByProfileId`); **não** recria global existente (cobre a decisão R12-S4); insere/atualiza local; (após R12-S4(a)) sobrescrita bloqueada.
- [x] `LocalCatalogProvider`: precedência barcode>nome; `ILike` por nome; fallback p/ `BaseIngredient`.
- [x] `GlobalCatalogProvider`: barcode vazio → null; achado cacheia local + `Source="GlobalPostgres"`; `DbUpdateException` degrada e retorna DTO.
- [x] `GenericFallbackProvider`: match por palavra (skip <3 chars) + fallback zerado + `name` nulo.
- [x] **Validator** `CrowdsourceProductRequestValidator`: macros negativos/acima do teto e barcode malformado → inválido; payload válido → válido.

## ⚙️🗄️ Nit de consistência
### R12-N1 🟢 — `Source` strings + comentários "SQLite" obsoletos (resíduo R11-B5)
- [x] DTO comenta `// LocalSqlite, OpenFoodFacts, GlobalProduct, GenericFallback` ([ProductNutritionDto.cs](backend/DTOs/Responses/ProductNutritionDto.cs#L26)) mas os providers emitem `"LocalCatalog"`/`"GlobalPostgres"`; a docstring de `LookupNutrition` ([PantryController.cs:238](backend/Controllers/PantryController.cs#L238)) ainda diz "SQLite Local" (resíduo da migração SQLite→Postgres).
- [x] **Fix:** padronizar `Source` em `const`/`enum` único, consumido pelos 4 providers; atualizar os comentários/docstrings obsoletos.

## ⚛️🎨 Frontend
- Nenhuma anomalia detectada nesta área (fatia backend/dados).

## 📌 Ordem recomendada (Rodada 12)
`R12-Q0 (🔴 build break — PRIMEIRO) → R12-S1 (rejeitar barcode) → R12-S2 (buffer) → R12-S3 (cancel token) → R12-S4 (decisão cross-família) → R12-B1/B2 (UoW/DbContextFactory — avaliar juntos) → R12-B3 (mapper/capitalização) → R12-D1 (N+1/trigram) → R12-QA (cobertura) → R12-D2/N1 (doc/nit)`.

> **Escopo:** R12-Q0 (dívida de build trazida pela re-auditoria) primeiro — desbloquear o projeto de integração; depois a continuação direta da fatia de nutrição (resíduos R11), sem revisitar áreas antigas. **Após implementar+verificar verde → commit & push** (`refactor: Rodada 12 — ...`). A verificação da R12 deve incluir o **build do projeto Integration** (lição do R12-Q0). Os itens de segurança (S1–S3) são pequenos e de alto valor → bom segundo lote.

> STATUS: IMPLEMENTADA E VERIFICADA 2026-06-20 — Rodada 12 concluída (cobertura de providers Local/Global/Generic depois fechada na suíte). Build do backend OK.

> ### ⚠️ Verificação de fechamento da R12 + migração Redis (2026-06-20, pós-rodada)
> - A migração `IMemoryCache → IDistributedCache` com Redis (commit `c2d0b93`, **fora do plano R12**) **quebrou o build de TODOS os projetos de teste** — 6 arquivos ainda instanciavam `MemoryCache`/`IMemoryCache` (`PermissionMiddlewareTests`, `TabAuthorizationHandlerTests`, `TwoFactorCommandHandlerTests`, `AuthenticateUserCommandHandlerTests`, `AuthControllerTests`, `AuthIntegrationTests`). Mesma classe de dívida do R12-Q0/R7-FIX.
> - **Corrigido (commit `85f0110`):** testes migrados para `MemoryDistributedCache` (impl. in-memory de `IDistributedCache`); cache-hit semeado via `SetString`/`SetStringAsync`+JSON (formato da produção); removidos mocks de `TryGetValue`/`Remove` (extension methods não-mockáveis).
> - **Verificado:** Backend UnitTests **464/464** ✅; IntegrationTests **compila** (0 erros, R12-Q0 fechado); runtime dos 23 integration exige **Docker** (Testcontainers) — sem Docker local falham por `DockerUnavailableException` (infra, não código). Frontend não tocado (113/113).
> - **Lição (3ª recorrência):** refator de assinatura/DI no backend exige `dotnet build` de UnitTests **E** IntegrationTests antes de commitar.

---

# 🔁 Rodada 13 — Infra NOVA: integração Redis (`IDistributedCache`) + bootstrap `WebApplicationExtensions` (PLANEJADA, não implementada) 2026-06-20

> Fatia NOVA, nunca auditada: o código de infraestrutura recém-introduzido pelos commits `c2d0b93` (migração `IMemoryCache→IDistributedCache` com Redis) e `f93f52a` (extração do bootstrap p/ `WebApplicationExtensions`). Auditoria por **3 esquadrões reais** (Backend Arq+C# · Segurança+DB · QA). As mudanças de frontend `CookingMode` empacotadas no commit Redis ficam para uma fatia futura. `system-admin` fora de escopo.
>
> **Pré-condição:** UnitTests **464/464** verde; Redis registrado via `AddStackExchangeRedisCache` (fallback `AddDistributedMemoryCache` sem conn string).

## ⚙️🛠️ Backend (Arquiteto + Inspetor C#)
### 🔴 R13-B1 — `PermissionMiddleware`/`TabAuthorizationHandler` sem resiliência a falha do Redis (SPOF runtime)
- [x] ✅ **FECHADO na R13-B1 (decisão: fail-open):** leitura/escrita de cache degradam p/ o banco via `IUserPermissionsCache` (try/catch `RedisException`); Redis fora não derruba mais requests. Teste do fail-open adicionado na R16-QA6.

### 🟡 R13-B2 — Lock de migração distribuído acopla o boot ao Redis (regressão da extração)
- [x] ✅ **FECHADO na R13-B2:** `RedisException` tratada separada do retry de DB (Redis fora → segue sem lock), `ConnectAsync`, loop de lock com limite finito (~60s). TTL do holder ajustado p/ 5min na R16-D1.

### 🟡 R13-B3 — Duplicação do bloco "ler-cache-ou-DB-e-gravar" (DRY) → extrair `IUserPermissionsCache`
- [x] ✅ **FECHADO na R13-B3:** `IUserPermissionsCache`/`UserPermissionsCache` (Singleton) centraliza serialização, TTL, `CancellationToken`, fail-open e JSON-safe; consumido por middleware + handler + 5 commands + 2 controllers.

### 🟡 R13-B4 — Invalidação incoerente: uns `Remove`, outros `Set` recomputado
- [x] ✅ **FECHADO na R13-B4:** todos os caminhos de mutação padronizados em `InvalidateAsync` (Remove/lazy reload); fim do `Set` recomputado (sem risco de gravar stale com novo TTL).

### 🟡 R13-B6 — `Deserialize` de entrada corrompida não trata `JsonException` nem invalida a chave
- [x] ✅ **FECHADO na R13-B6:** o `try/catch (JsonException)` vive agora no `UserPermissionsCache.TryGetAsync` (invalida a entrada corrompida e trata como miss); middleware/handler consomem o cache resiliente.

### 🟢 R13-B7 — `ConnectionMultiplexer.Connect` síncrono + 2º multiplexer só p/ o lock
- [x] ✅ **FECHADO na R13-B2/B7:** `ConnectionMultiplexer.ConnectAsync` (assíncrono), com try/catch `RedisException` desacoplado do retry de DB.

### 🟢 R13-B8 — Uso direto de `StackExchange.Redis` via dependência transitiva
- [x] ✅ **FECHADO na R13-B8:** `PackageReference` explícito de `StackExchange.Redis` 2.7.27 no csproj.

### 🟢 R13-B9 — `CancellationToken` não propagado às chamadas de cache nos commands
- [x] ✅ **FECHADO na R13-B9:** `CancellationToken` propagado às operações de cache (via `IUserPermissionsCache`) e aos `UpdateAsync` que faltavam.

### 🟢 R13-B10 / S4 — Chaves de cache montadas inline, fora de `CacheKeys`
- [x] ✅ **FECHADO na R13-B10:** chaves centralizadas em `CacheKeys` (`GetUserPermissionsKey`, `GetProfileOwnerKey`, `GetTotpPendingKey`, `GetTotpSetupKey`, `MigrationLock`).

## 🛡️ Segurança
### 🟡 R13-S1 — Redis sem `requirepass` (sem AUTH)
- [x] ✅ **FECHADO na R13-S1:** Redis com `--requirepass ${REDIS_PASSWORD}` no docker-compose + senha na conn string + healthcheck com `-a`.

### 🟡 R13-S2 — Envenenamento de cache → escalonamento de privilégio (depende de R13-S1)
- [x] ✅ **MITIGADO na R13-S2 (via R13-S1):** com Redis AUTH (requirepass) o cache não é gravável por terceiros na rede. Decisão registrada de MANTER a leitura do cache (não trocar por JWT — claim fica obsoleto, mandato do R3).

### 🟢 R13-S3 — Segredo TOTP pendente em texto claro no Redis
- [x] ✅ **FECHADO na R16-S3:** `SetupTwoFactorCommandHandler` grava `ITotpSecretProtector.Protect(base32)` no Redis; `ConfirmTwoFactorCommandHandler` faz `Unprotect` (try/catch→false se corrompido) antes de verificar. O claro só vai ao cliente (DTO/QR). Testes Setup/Confirm atualizados + caso pendente-corrompido.

## 🗄️ Banco de Dados
### ✅ R13-D3 — Invalidação de cache cobre TODOS os caminhos de mutação de permissão (VERIFICADO, sem ação)
- Confirmado por agente: UpdateMemberRole/RemoveFromFamily (Set), LeaveFamily/DeleteUserAccount/HandleFamilyAdminTransfer (Remove), AuthenticateUser/FamilyController/UsersController — todos invalidam. Nenhum caminho de escrita sem invalidação. Sub-nota benigna: caminho de "família vazia" em `RemoveFromFamilyCommand`/`HandleFamilyAdminTransfer` não toca cache, mas não há terceiros relevantes.
### 🟢 R13-D1 — Lock de migração mitiga a corrida do R2-D2 (com caveats → ver R13-B2)
- TTL de 60s pode liberar o lock durante migração longa (>60s); `MigrateAsync` do EF é idempotente (`__EFMigrationsHistory`), risco baixo. Avaliar renovação/TTL maior. Baixa prioridade.

## 🧪 QA
### 🔴 R13-QA1 — Invalidação de cache de permissões NÃO é testada em lugar nenhum (P0)
- [x] ✅ **FECHADO na R13-QA1:** `UserPermissionsInvalidationTests` assere invalidação de `UserPerms_{id}` em UpdateMemberRole/LeaveFamily/RemoveFromFamily (via `MemoryDistributedCache`).

### 🔴 R13-QA2 — Promoção a SuperAdmin não assere a invalidação (P0)
- [x] ✅ **FECHADO na R13-QA2:** promoção SuperAdmin assere invalidação do cache de permissões.

### 🟡 R13-QA3 — Handlers `SetupTwoFactor` e `DisableTwoFactor` sem nenhum teste (P1)
- [x] ✅ **FECHADO na R13-QA3:** testes de `SetupTwoFactorCommandHandler` (NotFound/happy) e `DisableTwoFactorCommandHandler` (NotFound/zera segredo). (Setup atualizado na R16-S3 p/ assertar segredo pendente cifrado.)

### 🟡 R13-QA4 — Casos de sucesso 2FA não confirmam consumo da chave (P1)
- [x] ✅ **FECHADO na R13-QA4:** testes do caminho feliz de `ConfirmTwoFactor`/`VerifyTotp` verificam consumo da chave (replay protection: chave nula pós-sucesso).

### 🟡 R13-QA5 — `WebApplicationExtensions.InitializeDatabaseAsync` grande, intestável, sem cobertura (P1)
- [x] ✅ **FECHADO na R15-A:** extraídos `MigrateTotpSecretsAsync`/`EnsureAdminSeedAsync` (públicos, testáveis) de `WebApplicationExtensions`; `InitializeDatabaseAsync` só os chama. +6 testes (EF InMemory) cobrindo o ramo silencioso (cifrado→não toca; claro→cifra; flag `anyMigrated`) e o seed (sem config/ausente/existente).

### 🟢 R13-QA6/7/8 — Resiliência / TTL / smoke de DI (P2)
- [x] ✅ **FECHADO na R16:** QA6 (fake `IDistributedCache` que lança `RedisException` → fail-open: TryGet=null, Set/Invalidate não lançam) + QA8 (smoke de DI: sem conn string→`MemoryDistributedCache`; com conn string→RedisCache sem conectar). QA7 (TTL via relógio fake) **PULADO** por fragilidade/baixo valor (não-item documentado).

## ⚛️🎨 Frontend
- Fora desta fatia (infra backend). As mudanças `CookingMode` empacotadas no commit Redis (`c2d0b93`) seguem **não auditadas** → candidatas a uma Rodada 14 dedicada.

## 📌 Ordem de execução recomendada (Rodada 13)
`R13-B3 (extrair IUserPermissionsCache — base p/ os demais) → R13-B1 (resiliência runtime, decisão fail-open) + R13-B6 (JSON corrompido) → R13-QA1 + R13-QA2 (testes de invalidação 🔴 P0) → R13-B2 (desacoplar lock de boot do retry de DB) → R13-B4 (padronizar invalidação) → R13-S1 (Redis requirepass) + R13-S2 (role do JWT) → R13-QA3/QA4/QA5 (cobertura 2FA + bootstrap) → R13-B7/B8/B9/B10 + R13-S3 + R13-QA6/7/8 (nits/decisões)`.

> **Escopo:** fatia nova de infra (Redis + bootstrap); sem revisitar áreas antigas. **Decisões a tomar antes de codar:** (1) fail-open vs fail-closed do cache de permissões (R13-B1); (2) derivar Role/tabs do JWT vs confiar no cache (R13-S2). **Verificação obrigatória:** build de UnitTests **E** IntegrationTests (lição recorrente). **Após verde → commit & push** (`refactor: Rodada 13 — ...`).

### ✅ Rodada 13 — IMPLEMENTADA E VERIFICADA 2026-06-20
> **Decisões tomadas:** (1) **fail-open** — falha de Redis degrada para o banco (fonte da verdade), nunca derruba a request; (2) **manter leitura do cache, NÃO trocar por JWT** (o claim fica obsoleto até relogar — mandato do R3); envenenamento mitigado fechando o R13-S1 (Redis com AUTH). Backend UnitTests **475/475** (era 464, +11); IntegrationTests **compila** (runtime exige Docker).
- **R13-B3 ✅ (backbone)** — novo [`IUserPermissionsCache`](backend/Services/IUserPermissionsCache.cs) + [`UserPermissionsCache`](backend/Services/Implementations/UserPermissionsCache.cs) (Singleton): centraliza serialização, TTL único (`Ttl=30min`), `CancellationToken`, **fail-open** (catch `RedisException`→null/log) e **JSON corrompido** (catch `JsonException`→invalida+miss). Consumido por middleware, handler, 5 commands e 2 controllers.
- **R13-B1 ✅** — resiliência no wrapper + try/catch `RedisException` no caminho `profile_owner` do `PermissionMiddleware`. Redis fora não derruba mais requests autenticadas.
- **R13-B6 ✅** — `JsonException` tratada no `TryGetAsync` (invalida a entrada corrompida).
- **R13-B4 ✅** — TODOS os caminhos de mutação padronizados em `InvalidateAsync` (lazy reload); `FamilyController` create/join e `UpdateMemberRole`/`RemoveFromFamily` deixaram de fazer `Set` recomputado.
- **R13-B9 ✅** — `CancellationToken` propagado às operações de cache (via wrapper) e aos `UpdateAsync` que faltavam.
- **R13-B10 ✅** — chaves centralizadas em `CacheKeys` (`GetProfileOwnerKey`, `GetTotpPendingKey`, `GetTotpSetupKey`, `MigrationLock`); consumidas por middleware, `AuthController`, `TwoFactorCommands` e o lock.
- **R13-B2 ✅** — lock de migração em `WebApplicationExtensions`: `ConnectAsync`, try/catch `RedisException` **separado** do retry de DB (Redis fora → segue sem lock, não mata o boot), loop com limite finito (~60s), release best-effort.
- **R13-B7 ✅** — `ConnectionMultiplexer.ConnectAsync` (era síncrono). **R13-B8 ✅** — `StackExchange.Redis` 2.7.27 referência explícita no csproj.
- **R13-S1 ✅** — Redis com `--requirepass ${REDIS_PASSWORD:-homesync_redis_dev}` no `docker-compose.yml` + senha na connection string do backend + healthcheck com `-a`. **R13-S2 ✅ (mitigado)** — fechado via S1 (cache não-gravável por terceiros); decisão de manter cache registrada. **R13-S3 ⏸️** — TOTP pendente em claro no Redis: TTL 10min + S1 mitigam; cifrar fica como resíduo (baixa prioridade).
- **R13-QA ✅** — +11 testes: `UserPermissionsCacheTests` (roundtrip/invalidate/JSON corrompido/miss), `UserPermissionsInvalidationTests` (QA1: UpdateMemberRole/LeaveFamily/RemoveFromFamily invalidam), QA2 (promoção SuperAdmin assere invalidação), QA3 (`SetupTwoFactor`/`DisableTwoFactor`), QA4 (consumo de chave TOTP em Verify/Confirm).
- **Resíduos ⏸️:** R13-D1 (TTL do lock p/ migração longa — baixo risco, EF idempotente), R13-QA5 (extrair `MigrateTotpSecrets`/`EnsureAdminSeed` testáveis de `WebApplicationExtensions`), R13-QA6/7/8 (teste de resiliência via fake que lança, TTL, smoke de DI), R13-S3 (cifrar TOTP pendente). Frontend `CookingMode` (empacotado no commit Redis) → candidato a R14.

---

## ⚛️🎨 Rodada 14 — Resiliência de rede + UX offline + `CookingMode` (frontend)

> Fatia nova: os 4 commits só-frontend pós-R13 (`9112e6b` timeout/offline/limpeza de banners, `b684ac7` embedding `VITE_API_BASE_URL`, `32834e4` fix CSS do CookingMode) + o `CookingMode` nunca auditado. **100% frontend** — backend/DB/segurança de servidor intactos. `system-admin/` fora de escopo.

### ✅ Rodada 14 — IMPLEMENTADA E VERIFICADA 2026-07-02
> Frontend `tsc -p tsconfig.json` exit 0 + Jest **120/120** (era 113; +7: 3 degradação offline + 1 contrato `makeTimeoutSignal` + 3 `CookingMode`). 13 suites (era 12). Nenhum arquivo backend tocado.
- **🟡 R14-F1 ✅ (correção)** — retry pós-401 reusava o mesmo `AbortSignal.timeout` já em contagem/abortado ([`core.ts`](frontend/src/services/api/core.ts) `handleAuthRefresh` espalhava `config.signal`). Extraído helper `makeTimeoutSignal(ms)` (com guard de ambiente) e o retry agora recebe um `signal` **fresco**; evita abortar o retry na hora sob rede lenta + refresh.
- **🟡 R14-F3 ✅ (correção, CookingMode)** — `currentStepIndex` não resetava ao trocar `id` sem desmontar ([`CookingMode.tsx`](frontend/src/components/CookingMode.tsx)); receita com menos passos → índice fora de range. Fix: `setCurrentStepIndex(0)` + `setLoading(true)` no effect de fetch.
- **🟡 R14-F2 ✅ (código morto)** — `showReconnected` (state + timer de 3 s) órfão em [`useOfflineSync.ts`](frontend/src/hooks/useOfflineSync.ts) desde que o `App.tsx` removeu o banner "✓ Sincronizado". Removido; hook simplificado (retorna só `isOnline`/`setIsOnline`).
- **🧪 R14-QA2 ✅ (P1)** — [`core.test.ts`](frontend/src/services/api/__tests__/core.test.ts): +3 casos de degradação (GET `fetch` rejeita → `getOfflineFallback` + evento `backend-status-changed{available:false}`; mutação rejeita → `handleOfflineMutation`; GET 503 → cache offline) + 1 de contrato do `makeTimeoutSignal`.
- **🧪 R14-QA1 ✅ (P1)** — novo [`CookingMode.test.tsx`](frontend/src/components/__tests__/CookingMode.test.tsx): loading→título/passo, next/prev navegam, último passo→`recipesApi.cook`+navigate. Hooks pesados (wake-lock/timer/swipe/voz) e carrossel mockados.
- **🟢 R14-N1 ✅ (consistência)** — [`useHeartbeat.ts`](frontend/src/hooks/useHeartbeat.ts) passou a reusar `makeTimeoutSignal(4000)` (antes chamava `AbortSignal.timeout` sem guard). Exportado via `services/api/index.ts`.
- **🟢 R14-S1 ✅ (verificado)** — `vite.config` embute via `define` **apenas** `process.env.VITE_API_BASE_URL` (URL, não segredo). Grep confirmou que é a única referência a `process.env.` no cliente → nada mais vaza no bundle. Sem mudança de código.
- **🟢 R14-N2 ⏸️ (deferido)** — inline styles do `CookingMode` são majoritariamente dinâmicos (cor/opacidade por estado) → legítimos pela política R6-F1; só o step-indicator tem estáticos misturados. Cosmético, não re-tocar sem quebra de contrato.

---

## 🧩 Rodada 15 — 4 fatias (dono pediu "Todos"): bootstrap testável + serviços utilitários + queries + CSS

> Escolha do dono = **todas** as 4 candidatas. Tratadas como sub-fases independentes, cada uma auditada no código real. `system-admin/` fora de escopo.

### ✅ Rodada 15 — IMPLEMENTADA E VERIFICADA 2026-07-02
> Backend UnitTests **482/482** (era 475, +7); IntegrationTests **build 0 erros** (runtime exige Docker). Frontend `tsc` exit 0 + Jest **120/120** (inalterado; R15-D é só CSS).

**R15-A — Bootstrap testável (backend):**
- **🟡 R15-A ✅** — [`WebApplicationExtensions.cs`](backend/Architecture/WebApplicationExtensions.cs) tinha `InitializeDatabaseAsync` como método-monstro misturando retry+lock+migração TOTP (ramo silencioso de re-cifragem)+seed do superadmin, **intestável**. Extraídos 2 métodos `public static` puros: `MigrateTotpSecretsAsync(db, protector, ct)` (retorna `anyMigrated`) e `EnsureAdminSeedAsync(db, config, logger, ct)` (retorna `created`). `InitializeDatabaseAsync` agora só os chama.
- **🧪 R15-A-QA ✅** — novo [`Tests/Architecture/WebApplicationBootstrapTests.cs`](backend/Tests/Architecture/WebApplicationBootstrapTests.cs) (+6, EF InMemory + protector fake): TOTP texto claro→re-cifra+true, já cifrado→intacto+false, sem segredo→false; seed sem config→false/0 users, ausente→cria SystemAdmin (email normalizado, hash≠claro)+true, existente→não duplica+false.

**R15-B — Serviços utilitários (backend):**
- **🟢 R15-B1 ✅ (nit)** — [`UnitConverterService`](backend/Services/Implementations/UnitConverterService.cs) usava `Console.WriteLine` para erro de I/O em código de servidor → trocado por `ILogger<UnitConverterService>?` opcional (`_logger?.LogWarning`). DI injeta automaticamente; ctor mantém compat (param default null → teste existente intacto).
- **🧪 R15-B2 ✅** — novo [`Tests/Services/SmtpEmailServiceTests.cs`](backend/Tests/Services/SmtpEmailServiceTests.cs) (+1): sem `Email:SmtpHost` (dev), `SendPasswordResetEmailAsync` loga (Warning) e retorna **sem lançar** (não tenta SMTP inexistente). `UnitConverterService` já tinha 10 testes sólidos — não foi necessário ampliar.
- **🟢 R15-B3 (verificado, sem ação)** — o `ForgotPasswordCommandHandler` já envolve o envio em try/catch (anti-enumeration preservado); o log do link em dev (com token) é intencional e só ocorre sem SMTP configurado.

**R15-C — Queries grandes (backend): 🟢 VEREDITO = SEM SPLIT.**
- [`RecipeQueries.cs`](backend/Features/Recipes/RecipeQueries.cs) (209 linhas, 7 query/handler coesos) e [`MealPlanQueries.cs`](backend/Features/MealPlan/MealPlanQueries.cs) (140) são **saudáveis** — bem abaixo do gatilho que motivou o split do `SystemLogsQueries` (614→381 no R7). N+1 confirmado ausente: `GenerateMealPlanShoppingListQueryHandler` usa batch `GetRecipesByIdsQuery` (comentário explícito). Split aqui seria over-engineering. **Nenhuma anomalia detectada nesta área.**

**R15-D — Débito cosmético CSS (frontend):**
- **🟢 R15-D ✅ (fecha R14-N2)** — step-indicator do [`CookingMode.tsx`](frontend/src/components/CookingMode.tsx): props estáticas (`height/borderRadius/transition`) movidas p/ `.stepDot` no [`CookingMode.module.css`](frontend/src/components/recipes/CookingMode.module.css); só `width`/`background` (dinâmicos) seguem inline.
- **🟢 R15-D2 (R9-F2) ⏸️ DEFERIDO — decisão do dono pendente:** as ~9 classes `u-*` single-use espalhadas por settings/recipes/shopping/diet NÃO foram tocadas — é **decisão** (reverter p/ inline vs tokens semânticos vs aceitar), não defeito, e mexer re-tocaria muitos arquivos já auditados sem quebra de contrato. Aguarda direção do dono numa rodada dedicada de CSS.

---

## 🔐 Rodada 16 — Resíduos R13 (Redis resiliência/segurança) + decisão R9-F2 (dono pediu "Todos")

> Dono delegou a ordem e pediu todos os resíduos abertos. Ordem: QA6 (fail-open) → S3 (cifrar TOTP pendente) → D1/QA8 (lock TTL/DI) → R9-F2 (decisão de CSS). `system-admin/` fora de escopo.

### ✅ Rodada 16 — IMPLEMENTADA E VERIFICADA 2026-07-02
> Backend UnitTests **488/488** (era 482, +6); IntegrationTests build 0 erros. Frontend `tsc` 0 + Jest **120/120** (R9-F2 é só CSS morta).
- **🔴 R16-QA6 ✅ (testa a decisão fail-open da R13):** novo [`Tests/Services/UserPermissionsCacheFailOpenTests.cs`](backend/Tests/Services/UserPermissionsCacheFailOpenTests.cs) (+3) com um `IDistributedCache` que lança `RedisException` em toda operação → `TryGetAsync` retorna null (degrada p/ banco) e `SetAsync`/`InvalidateAsync` não lançam. Garante que uma queda do Redis nunca derruba request autenticada.
- **🟢 R16-S3 ✅ (cifra TOTP pendente no Redis):** [`TwoFactorCommands.cs`](backend/Features/Auth/TwoFactorCommands.cs) — `SetupTwoFactorCommandHandler` grava `ITotpSecretProtector.Protect(base32)` no cache (antes era texto claro por 10 min); `ConfirmTwoFactorCommandHandler` faz `Unprotect` (try/catch→false se corrompido) antes de verificar. O segredo em claro só vai ao cliente (DTO/QR). Testes de Setup/Confirm atualizados + caso "pendente corrompido→false" (+1). Fecha R13-S3.
- **🟢 R16-D1 ✅ (lock TTL):** [`WebApplicationExtensions.cs`](backend/Architecture/WebApplicationExtensions.cs) — TTL do lock de migração 60s→**5 min** (cobre migração realista sem expirar no meio; ainda auto-libera em crash; `MigrateAsync` idempotente como rede de segurança).
- **🟢 R16-QA8 ✅ (smoke de DI):** novo [`Tests/Architecture/DependencyInjectionCacheTests.cs`](backend/Tests/Architecture/DependencyInjectionCacheTests.cs) (+2) — sem `ConnectionStrings:Redis` resolve `MemoryDistributedCache`; com a conn string resolve o cache Redis **sem conectar** (lazy). Protege o switch de DI contra regressão.
- **🟢 R16-QA7 ⏸️ PULADO (decisão):** teste de TTL do cache via `TimeProvider`/relógio fake é notoriamente frágil e de baixo valor (a memória já o marcava assim) — não vale a manutenção. Documentado como não-item.
- **🟢 R16 / R9-F2 ✅ (decisão tomada = remover CSS morta; NÃO reverter as vivas):** a inspeção revelou **dezenas** (não ~9) de classes `u-*` de valor único (artefatos 1:1 da migração R5-F1/R6-F1). Reverter as **vivas** para inline re-tocaria dezenas de arquivos já auditados (risco tipo a regressão R9-F1) sem ganho real → **decisão: manter as vivas como estão** (padrão aceito). Ação segura executada: **removida a CSS morta** deixada pela remoção do banner na R14 — bloco `.status-pill`/`-online`/`-offline`/`-sync`, os 2 `@keyframes sync-pulse` duplicados (sem consumidor) e 6 classes `u-*` do banner (`u-position-fixed`, `u-bottom-80px`, `u-right-16px`, `u-z-index-9999`, `u-box-shadow-…`, `u-transition-all-0-5s-ease`), mantendo `u-pointer-events-none` (1 uso). Grep confirmou 0 refs remanescentes. **R9-F2 encerrado.**

---

## ✅ Rodada 17 — IMPLEMENTADA E VERIFICADA (varredura FRESCA por 3 esquadrões reais, 2026-07-02 / fechada 2026-07-03)

> Primeira varredura ampla nova desde a R13 (as R14–R16 foram guiadas por resíduos). 3 agentes general-purpose (Backend/Seg, Banco/Arq, Front/QA). **Achados 🔴 abaixo VERIFICADOS no código** (1 falso-positivo do esquadrão foi barrado). `system-admin` fora de escopo.
> **STATUS FINAL (2026-07-03): TODOS os 🔴 e 🟡 acionáveis implementados.** Backend UnitTests **508/508**, IntegrationTests build 0 erros, frontend Jest **154/154 (15 suítes)**. Ver "Fechamento R17" ao fim da seção.

### 🔴 Confirmados (verificados)
- **R17-S1 🔴 IDOR de Perfis (BOLA):** [`ProfilesController.cs:54,90,115`](backend/Controllers/ProfilesController.cs#L54) despacham `GetProfileByIdQuery`/`UpdateProfileCommand`/`DeleteProfileCommand` com `id` cru; nenhum handler filtra `OwnerId` ([`AuthQueries.cs:171-174`](backend/Features/Auth/AuthQueries.cs#L171), [`UpdateProfileCommand.cs:31`](backend/Features/Auth/Commands/UpdateProfileCommand.cs#L31), [`DeleteProfileCommand.cs:31`](backend/Features/Auth/Commands/DeleteProfileCommand.cs#L31)). Qualquer autenticado lê/edita/apaga perfil de outra família (inclui `ReadOnlyPin` em claro). Contraste: `GetAllProfilesQueryHandler` escopa por `OwnerId`. **Fix:** carregar o perfil e exigir `OwnerId == (FamilyId ?? UserId)` nas 3 ops, tratando `OwnerId == null` como legado (igual ao `GetAll`).
- **R17-S2 🔴 IDOR delete DietLog:** [`DietController.cs:113`](backend/Controllers/DietController.cs#L113) → [`DietCommands.cs:93-96`](backend/Features/Diet/DietCommands.cs#L93) faz `DeleteAsync(id)` sem validar `ProfileId`. **Fix:** carregar o log e comparar `ProfileId == ActiveProfileId` antes de excluir.
- **R17-S3 🔴 IDOR delete MealPlan:** [`DietController.cs:210`](backend/Controllers/DietController.cs#L210) → [`MealPlanCommands.cs:69-72`](backend/Features/MealPlan/MealPlanCommands.cs#L69), idem. **Fix:** validar dono (por `ProfileId`) antes de excluir.
- **R17-F1 🔴 Navegação web quebrada:** [`Layout.tsx:57,78,90`](frontend/src/components/Layout.tsx#L57) usam `isNative` (referência da função, sempre truthy) em vez de `isNative()`. Na web: `getFallbackRoute` (recipes→`/`), `defaultTab` e `showRecipeFab` vão pro ramo nativo errado. Linha 19 (`isNative()`) está correta. **Fix:** `isNative` → `isNative()` nas 3 (o esquadrão citou 4ª ocorrência ~160; conferir).
- **R17-B1 🔴 Baixa de dispensa não-atômica:** [`RecipeCookedEventHandler.cs:73`](backend/DomainEvents/RecipeCookedEventHandler.cs#L73) faz `SendAsync(DeductPantryItemQuantityCommand)` dentro do loop de ingredientes; `MediatorBus` ([`MediatorBus.cs:24-31`](backend/Architecture/CQRS/MediatorBus.cs#L24)) abre 1 escopo/commit por comando → N transações; falha no meio deixa dispensa parcialmente deduzida. **Fix:** deduzir via `_pantryRepository` no mesmo escopo do handler (commit único do `DomainEventDispatcher`).

### ❌ Falso-positivo barrado (não re-levantar)
- Esquadrão de Banco alegou `IX_RefreshTokens_Token` não-único — **FALSO**: a migração tem `unique: true` ([`20260620191607_InitialCreate.cs:429`](backend/Migrations/20260620191607_InitialCreate.cs#L429)); snapshot/modelo consistentes.

### 🟡 Reais (menor urgência)
- **R17-B2 🟡 Concorrência otimista inócua:** `Version` é `int` marcado `IsConcurrencyToken()` ([`AppDbContext.cs:59-78`](backend/Repositories/AppDbContext.cs#L59)) mas **nunca incrementado** → `WHERE Version=@old` sempre casa; o retry de [`PantryCommands.cs:76-98`](backend/Features/Pantry/PantryCommands.cs#L76) (catch de `DbUpdateConcurrencyException`/reload no mesmo DbContext rastreado) é código morto → lost update em deduções simultâneas. **Fix:** `.UseXminAsConcurrencyToken()` (Npgsql) ou bump manual de `Version` + `entry.Reload()` no retry.
- **R17-B3 🟡 Refresh token sem detecção de reuso:** [`RotateRefreshTokenCommand.cs:33-35`](backend/Features/Auth/Commands/RotateRefreshTokenCommand.cs#L33) só rejeita token revogado; não revoga a cadeia do usuário ao detectar replay. **Fix:** ao achar token com `IsRevoked==true`, revogar todos os refresh ativos do `UserId`.
- **R17-B4 🟡 Transações compostas não-atômicas (dívida já conhecida):** `MediatorBus` cria escopo/commit por comando → handlers que chamam `SendAsync` internamente (RemoveFromFamily→transfer, AddDietLogEntry→Upsert, GenerateWeeklyMealPlan→Upsert) não são atômicos. Já registrado como dívida no contexto do projeto.
- **R17-F2 🟡 leak listener `online`:** [`offlineSync.ts:160-162`](frontend/src/services/offlineSync.ts#L160)/[`useOfflineSync.ts`](frontend/src/hooks/useOfflineSync.ts) `setupOnlineListener` nunca remove o listener. **Fix:** retornar a função p/ `removeEventListener` no cleanup.
- **R17-F3 🟡 DELETE offline de item `temp_` gera órfão:** [`offlineInterceptor.ts:122-127`](frontend/src/services/api/offlineInterceptor.ts#L122) enfileira DELETE com id `temp_…`; no sync o CREATE cria no servidor e o DELETE dá 404 (descartado) → órfão. **Fix:** se `id` começa com `temp_`, remover do cache e cancelar o CREATE na fila (o branch `/completed` já trata `temp_`, o unitário não).
- **R17-F4 🟡 `RecipeCard` definido dentro de `HomePage`** ([`HomePage.tsx:68`](frontend/src/pages/HomePage.tsx#L68)) → remonta a subárvore a cada tecla da busca. **Fix:** extrair p/ fora do componente.

### 🟢 / QA
- Nits: SignalR broadcast por `ActiveProfileId` vs grupo por `familyId` (realtime some p/ contas multi-perfil); `GetShoppingSuggestionsQueryHandler` pesado (~8 queries + `BaseIngredients.ToList()` por tecla); ausência global de `AsNoTracking`; `Price`/macros em `double`; debounce de `AutocompleteInput` não limpo no unmount; race no `logger.syncOfflineLogs`.
- **QA (P0):** **zero testes** em [`offlineSync.ts`](frontend/src/services/offlineSync.ts) (backoff/descarte permanente/fila) e [`offlineInterceptor.ts`](frontend/src/services/api/offlineInterceptor.ts) (temp-id lifecycle, batch, /deduct, /completed) — núcleo do sync e onde vive o R17-F3.

### Ordem sugerida (quando o dono liberar)
`R17-S1/S2/S3 (IDOR 🔴) → R17-F1 (nav web) → R17-B1 (dedução atômica) → R17-B2/B3 (concorrência/refresh) → R17-F2/F3/F4 (front) → QA offlineSync/offlineInterceptor`. IDOR exige tratar `OwnerId == null` legado. Verificar UnitTests **E** IntegrationTests após mexer em autorização.

### ✅ Fechamento R17 (2026-07-03)
Sessão colaborativa (dono editando no IDE + assistente em paralelo). Estado final verde: Backend UnitTests **508/508**, IntegrationTests build **0 erros**, frontend Jest **154/154 (15 suítes)**.

- **S1 IDOR Perfis ✅** — `GetOwnedProfileByIdQuery` + `ProfileOwnership.IsOwnedBy` (legado `OwnerId==null` OU `OwnerId==(FamilyId??UserId)`); `Update/DeleteProfileCommandHandler` com `IUserContext` lançam NotFound se não-dono (anti-enumeração); `ProfilesController` fino. (commitado em `403786f`)
- **S2/S3 IDOR delete DietLog/MealPlan ✅** — `Delete{DietLog,MealPlan}CommandHandler` carregam a entidade (null→idempotente) e negam se dono ≠ chamador. **Edge do ActiveProfileId (Tarefa 3) RESOLVIDO**: guard reescrito como fail-closed a favor do DONO — `!string.IsNullOrEmpty(log.ProfileId) && log.ProfileId != profileId`. Registro SEM ProfileId é legado (excluível); registro COM dono exige match, negando inclusive quando o chamador não tem `ActiveProfileId` (que nunca ocorre autenticado — cai em `UserId`).
- **F1 nav web ✅** — `Layout.tsx` usa `isNativeApp` (chamada) nas 4 ocorrências. (commitado em `403786f`)
- **B1 dedução atômica ✅** — `RecipeCookedEventHandler` deduz via `_pantryRepository` no mesmo escopo (commit único do `DomainEventDispatcher`), sem `SendAsync` por ingrediente. (commitado em `403786f`)
> ### ⚠️ Verificação de fechamento da R12 + migração Redis (2026-06-20, pós-rodada)
> - A migração `IMemoryCache → IDistributedCache` com Redis (commit `c2d0b93`, **fora do plano R12**) **quebrou o build de TODOS os projetos de teste** — 6 arquivos ainda instanciavam `MemoryCache`/`IMemoryCache` (`PermissionMiddlewareTests`, `TabAuthorizationHandlerTests`, `TwoFactorCommandHandlerTests`, `AuthenticateUserCommandHandlerTests`, `AuthControllerTests`, `AuthIntegrationTests`). Mesma classe de dívida do R12-Q0/R7-FIX.
> - **Corrigido (commit `85f0110`):** testes migrados para `MemoryDistributedCache` (impl. in-memory de `IDistributedCache`); cache-hit semeado via `SetString`/`SetStringAsync`+JSON (formato da produção); removidos mocks de `TryGetValue`/`Remove` (extension methods não-mockáveis).
> - **Verificado:** Backend UnitTests **464/464** ✅; IntegrationTests **compila** (0 erros, R12-Q0 fechado); runtime dos 23 integration exige **Docker** (Testcontainers) — sem Docker local falham por `DockerUnavailableException` (infra, não código). Frontend não tocado (113/113).
> - **Lição (3ª recorrência):** refator de assinatura/DI no backend exige `dotnet build` de UnitTests **E** IntegrationTests antes de commitar.

---

# 🔁 Rodada 13 — Infra NOVA: integração Redis (`IDistributedCache`) + bootstrap `WebApplicationExtensions` (PLANEJADA, não implementada) 2026-06-20

> Fatia NOVA, nunca auditada: o código de infraestrutura recém-introduzido pelos commits `c2d0b93` (migração `IMemoryCache→IDistributedCache` com Redis) e `f93f52a` (extração do bootstrap p/ `WebApplicationExtensions`). Auditoria por **3 esquadrões reais** (Backend Arq+C# · Segurança+DB · QA). As mudanças de frontend `CookingMode` empacotadas no commit Redis ficam para uma fatia futura. `system-admin` fora de escopo.
>
> **Pré-condição:** UnitTests **464/464** verde; Redis registrado via `AddStackExchangeRedisCache` (fallback `AddDistributedMemoryCache` sem conn string).

## ⚙️🛠️ Backend (Arquiteto + Inspetor C#)
### 🔴 R13-B1 — `PermissionMiddleware`/`TabAuthorizationHandler` sem resiliência a falha do Redis (SPOF runtime)
- [x] ✅ **FECHADO na R13-B1 (decisão: fail-open):** leitura/escrita de cache degradam p/ o banco via `IUserPermissionsCache` (try/catch `RedisException`); Redis fora não derruba mais requests. Teste do fail-open adicionado na R16-QA6.

### 🟡 R13-B2 — Lock de migração distribuído acopla o boot ao Redis (regressão da extração)
- [x] ✅ **FECHADO na R13-B2:** `RedisException` tratada separada do retry de DB (Redis fora → segue sem lock), `ConnectAsync`, loop de lock com limite finito (~60s). TTL do holder ajustado p/ 5min na R16-D1.

### 🟡 R13-B3 — Duplicação do bloco "ler-cache-ou-DB-e-gravar" (DRY) → extrair `IUserPermissionsCache`
- [x] ✅ **FECHADO na R13-B3:** `IUserPermissionsCache`/`UserPermissionsCache` (Singleton) centraliza serialização, TTL, `CancellationToken`, fail-open e JSON-safe; consumido por middleware + handler + 5 commands + 2 controllers.

### 🟡 R13-B4 — Invalidação incoerente: uns `Remove`, outros `Set` recomputado
- [x] ✅ **FECHADO na R13-B4:** todos os caminhos de mutação padronizados em `InvalidateAsync` (Remove/lazy reload); fim do `Set` recomputado (sem risco de gravar stale com novo TTL).

### 🟡 R13-B6 — `Deserialize` de entrada corrompida não trata `JsonException` nem invalida a chave
- [x] ✅ **FECHADO na R13-B6:** o `try/catch (JsonException)` vive agora no `UserPermissionsCache.TryGetAsync` (invalida a entrada corrompida e trata como miss); middleware/handler consomem o cache resiliente.

### 🟢 R13-B7 — `ConnectionMultiplexer.Connect` síncrono + 2º multiplexer só p/ o lock
- [x] ✅ **FECHADO na R13-B2/B7:** `ConnectionMultiplexer.ConnectAsync` (assíncrono), com try/catch `RedisException` desacoplado do retry de DB.

### 🟢 R13-B8 — Uso direto de `StackExchange.Redis` via dependência transitiva
- [x] ✅ **FECHADO na R13-B8:** `PackageReference` explícito de `StackExchange.Redis` 2.7.27 no csproj.

### 🟢 R13-B9 — `CancellationToken` não propagado às chamadas de cache nos commands
- [x] ✅ **FECHADO na R13-B9:** `CancellationToken` propagado às operações de cache (via `IUserPermissionsCache`) e aos `UpdateAsync` que faltavam.

### 🟢 R13-B10 / S4 — Chaves de cache montadas inline, fora de `CacheKeys`
- [x] ✅ **FECHADO na R13-B10:** chaves centralizadas em `CacheKeys` (`GetUserPermissionsKey`, `GetProfileOwnerKey`, `GetTotpPendingKey`, `GetTotpSetupKey`, `MigrationLock`).

## 🛡️ Segurança
### 🟡 R13-S1 — Redis sem `requirepass` (sem AUTH)
- [x] ✅ **FECHADO na R13-S1:** Redis com `--requirepass ${REDIS_PASSWORD}` no docker-compose + senha na conn string + healthcheck com `-a`.

### 🟡 R13-S2 — Envenenamento de cache → escalonamento de privilégio (depende de R13-S1)
- [x] ✅ **MITIGADO na R13-S2 (via R13-S1):** com Redis AUTH (requirepass) o cache não é gravável por terceiros na rede. Decisão registrada de MANTER a leitura do cache (não trocar por JWT — claim fica obsoleto, mandato do R3).

### 🟢 R13-S3 — Segredo TOTP pendente em texto claro no Redis
- [x] ✅ **FECHADO na R16-S3:** `SetupTwoFactorCommandHandler` grava `ITotpSecretProtector.Protect(base32)` no Redis; `ConfirmTwoFactorCommandHandler` faz `Unprotect` (try/catch→false se corrompido) antes de verificar. O claro só vai ao cliente (DTO/QR). Testes Setup/Confirm atualizados + caso pendente-corrompido.

## 🗄️ Banco de Dados
### ✅ R13-D3 — Invalidação de cache cobre TODOS os caminhos de mutação de permissão (VERIFICADO, sem ação)
- Confirmado por agente: UpdateMemberRole/RemoveFromFamily (Set), LeaveFamily/DeleteUserAccount/HandleFamilyAdminTransfer (Remove), AuthenticateUser/FamilyController/UsersController — todos invalidam. Nenhum caminho de escrita sem invalidação. Sub-nota benigna: caminho de "família vazia" em `RemoveFromFamilyCommand`/`HandleFamilyAdminTransfer` não toca cache, mas não há terceiros relevantes.
### 🟢 R13-D1 — Lock de migração mitiga a corrida do R2-D2 (com caveats → ver R13-B2)
- TTL de 60s pode liberar o lock durante migração longa (>60s); `MigrateAsync` do EF é idempotente (`__EFMigrationsHistory`), risco baixo. Avaliar renovação/TTL maior. Baixa prioridade.

## 🧪 QA
### 🔴 R13-QA1 — Invalidação de cache de permissões NÃO é testada em lugar nenhum (P0)
- [x] ✅ **FECHADO na R13-QA1:** `UserPermissionsInvalidationTests` assere invalidação de `UserPerms_{id}` em UpdateMemberRole/LeaveFamily/RemoveFromFamily (via `MemoryDistributedCache`).

### 🔴 R13-QA2 — Promoção a SuperAdmin não assere a invalidação (P0)
- [x] ✅ **FECHADO na R13-QA2:** promoção SuperAdmin assere invalidação do cache de permissões.

### 🟡 R13-QA3 — Handlers `SetupTwoFactor` e `DisableTwoFactor` sem nenhum teste (P1)
- [x] ✅ **FECHADO na R13-QA3:** testes de `SetupTwoFactorCommandHandler` (NotFound/happy) e `DisableTwoFactorCommandHandler` (NotFound/zera segredo). (Setup atualizado na R16-S3 p/ assertar segredo pendente cifrado.)

### 🟡 R13-QA4 — Casos de sucesso 2FA não confirmam consumo da chave (P1)
- [x] ✅ **FECHADO na R13-QA4:** testes do caminho feliz de `ConfirmTwoFactor`/`VerifyTotp` verificam consumo da chave (replay protection: chave nula pós-sucesso).

### 🟡 R13-QA5 — `WebApplicationExtensions.InitializeDatabaseAsync` grande, intestável, sem cobertura (P1)
- [x] ✅ **FECHADO na R15-A:** extraídos `MigrateTotpSecretsAsync`/`EnsureAdminSeedAsync` (públicos, testáveis) de `WebApplicationExtensions`; `InitializeDatabaseAsync` só os chama. +6 testes (EF InMemory) cobrindo o ramo silencioso (cifrado→não toca; claro→cifra; flag `anyMigrated`) e o seed (sem config/ausente/existente).

### 🟢 R13-QA6/7/8 — Resiliência / TTL / smoke de DI (P2)
- [x] ✅ **FECHADO na R16:** QA6 (fake `IDistributedCache` que lança `RedisException` → fail-open: TryGet=null, Set/Invalidate não lançam) + QA8 (smoke de DI: sem conn string→`MemoryDistributedCache`; com conn string→RedisCache sem conectar). QA7 (TTL via relógio fake) **PULADO** por fragilidade/baixo valor (não-item documentado).

## ⚛️🎨 Frontend
- Fora desta fatia (infra backend). As mudanças `CookingMode` empacotadas no commit Redis (`c2d0b93`) seguem **não auditadas** → candidatas a uma Rodada 14 dedicada.

## 📌 Ordem de execução recomendada (Rodada 13)
`R13-B3 (extrair IUserPermissionsCache — base p/ os demais) → R13-B1 (resiliência runtime, decisão fail-open) + R13-B6 (JSON corrompido) → R13-QA1 + R13-QA2 (testes de invalidação 🔴 P0) → R13-B2 (desacoplar lock de boot do retry de DB) → R13-B4 (padronizar invalidação) → R13-S1 (Redis requirepass) + R13-S2 (role do JWT) → R13-QA3/QA4/QA5 (cobertura 2FA + bootstrap) → R13-B7/B8/B9/B10 + R13-S3 + R13-QA6/7/8 (nits/decisões)`.

> **Escopo:** fatia nova de infra (Redis + bootstrap); sem revisitar áreas antigas. **Decisões a tomar antes de codar:** (1) fail-open vs fail-closed do cache de permissões (R13-B1); (2) derivar Role/tabs do JWT vs confiar no cache (R13-S2). **Verificação obrigatória:** build de UnitTests **E** IntegrationTests (lição recorrente). **Após verde → commit & push** (`refactor: Rodada 13 — ...`).

### ✅ Rodada 13 — IMPLEMENTADA E VERIFICADA 2026-06-20
> **Decisões tomadas:** (1) **fail-open** — falha de Redis degrada para o banco (fonte da verdade), nunca derruba a request; (2) **manter leitura do cache, NÃO trocar por JWT** (o claim fica obsoleto até relogar — mandato do R3); envenenamento mitigado fechando o R13-S1 (Redis com AUTH). Backend UnitTests **475/475** (era 464, +11); IntegrationTests **compila** (runtime exige Docker).
- **R13-B3 ✅ (backbone)** — novo [`IUserPermissionsCache`](backend/Services/IUserPermissionsCache.cs) + [`UserPermissionsCache`](backend/Services/Implementations/UserPermissionsCache.cs) (Singleton): centraliza serialização, TTL único (`Ttl=30min`), `CancellationToken`, **fail-open** (catch `RedisException`→null/log) e **JSON corrompido** (catch `JsonException`→invalida+miss). Consumido por middleware, handler, 5 commands e 2 controllers.
- **R13-B1 ✅** — resiliência no wrapper + try/catch `RedisException` no caminho `profile_owner` do `PermissionMiddleware`. Redis fora não derruba mais requests autenticadas.
- **R13-B6 ✅** — `JsonException` tratada no `TryGetAsync` (invalida a entrada corrompida).
- **R13-B4 ✅** — TODOS os caminhos de mutação padronizados em `InvalidateAsync` (lazy reload); `FamilyController` create/join e `UpdateMemberRole`/`RemoveFromFamily` deixaram de fazer `Set` recomputado.
- **R13-B9 ✅** — `CancellationToken` propagado às operações de cache (via wrapper) e aos `UpdateAsync` que faltavam.
- **R13-B10 ✅** — chaves centralizadas em `CacheKeys` (`GetProfileOwnerKey`, `GetTotpPendingKey`, `GetTotpSetupKey`, `MigrationLock`); consumidas por middleware, `AuthController`, `TwoFactorCommands` e o lock.
- **R13-B2 ✅** — lock de migração em `WebApplicationExtensions`: `ConnectAsync`, try/catch `RedisException` **separado** do retry de DB (Redis fora → segue sem lock, não mata o boot), loop com limite finito (~60s), release best-effort.
- **R13-B7 ✅** — `ConnectionMultiplexer.ConnectAsync` (era síncrono). **R13-B8 ✅** — `StackExchange.Redis` 2.7.27 referência explícita no csproj.
- **R13-S1 ✅** — Redis com `--requirepass ${REDIS_PASSWORD:-homesync_redis_dev}` no `docker-compose.yml` + senha na connection string do backend + healthcheck com `-a`. **R13-S2 ✅ (mitigado)** — fechado via S1 (cache não-gravável por terceiros); decisão de manter cache registrada. **R13-S3 ⏸️** — TOTP pendente em claro no Redis: TTL 10min + S1 mitigam; cifrar fica como resíduo (baixa prioridade).
- **R13-QA ✅** — +11 testes: `UserPermissionsCacheTests` (roundtrip/invalidate/JSON corrompido/miss), `UserPermissionsInvalidationTests` (QA1: UpdateMemberRole/LeaveFamily/RemoveFromFamily invalidam), QA2 (promoção SuperAdmin assere invalidação), QA3 (`SetupTwoFactor`/`DisableTwoFactor`), QA4 (consumo de chave TOTP em Verify/Confirm).
- **Resíduos ⏸️:** R13-D1 (TTL do lock p/ migração longa — baixo risco, EF idempotente), R13-QA5 (extrair `MigrateTotpSecrets`/`EnsureAdminSeed` testáveis de `WebApplicationExtensions`), R13-QA6/7/8 (teste de resiliência via fake que lança, TTL, smoke de DI), R13-S3 (cifrar TOTP pendente). Frontend `CookingMode` (empacotado no commit Redis) → candidato a R14.

---

## ⚛️🎨 Rodada 14 — Resiliência de rede + UX offline + `CookingMode` (frontend)

> Fatia nova: os 4 commits só-frontend pós-R13 (`9112e6b` timeout/offline/limpeza de banners, `b684ac7` embedding `VITE_API_BASE_URL`, `32834e4` fix CSS do CookingMode) + o `CookingMode` nunca auditado. **100% frontend** — backend/DB/segurança de servidor intactos. `system-admin/` fora de escopo.

### ✅ Rodada 14 — IMPLEMENTADA E VERIFICADA 2026-07-02
> Frontend `tsc -p tsconfig.json` exit 0 + Jest **120/120** (era 113; +7: 3 degradação offline + 1 contrato `makeTimeoutSignal` + 3 `CookingMode`). 13 suites (era 12). Nenhum arquivo backend tocado.
- **🟡 R14-F1 ✅ (correção)** — retry pós-401 reusava o mesmo `AbortSignal.timeout` já em contagem/abortado ([`core.ts`](frontend/src/services/api/core.ts) `handleAuthRefresh` espalhava `config.signal`). Extraído helper `makeTimeoutSignal(ms)` (com guard de ambiente) e o retry agora recebe um `signal` **fresco**; evita abortar the retry na hora sob rede lenta + refresh.
- **🟡 R14-F3 ✅ (correção, CookingMode)** — `currentStepIndex` não resetava ao trocar `id` sem desmontar ([`CookingMode.tsx`](frontend/src/components/CookingMode.tsx)); receita com menos passos → índice fora de range. Fix: `setCurrentStepIndex(0)` + `setLoading(true)` no effect de fetch.
- **🟡 R14-F2 ✅ (código morto)** — `showReconnected` (state + timer de 3 s) órfão em [`useOfflineSync.ts`](frontend/src/hooks/useOfflineSync.ts) desde que o `App.tsx` removeu o banner "✓ Sincronizado". Removido; hook simplificado (retorna só `isOnline`/`setIsOnline`).
- **🧪 R14-QA2 ✅ (P1)** — [`core.test.ts`](frontend/src/services/api/__tests__/core.test.ts): +3 casos de degradação (GET `fetch` rejeita → `getOfflineFallback` + evento `backend-status-changed{available:false}`; mutação rejeita → `handleOfflineMutation`; GET 503 → cache offline) + 1 de contrato do `makeTimeoutSignal`.
- **🧪 R14-QA1 ✅ (P1)** — novo [`CookingMode.test.tsx`](frontend/src/components/__tests__/CookingMode.test.tsx): loading→título/passo, next/prev navegam, último passo→`recipesApi.cook`+navigate. Hooks pesados (wake-lock/timer/swipe/voz) e carrossel mockados.
- **🟢 R14-N1 ✅ (consistência)** — [`useHeartbeat.ts`](frontend/src/hooks/useHeartbeat.ts) passou a reusar `makeTimeoutSignal(4000)` (antes chamava `AbortSignal.timeout` sem guard). Exportado via `services/api/index.ts`.
- **🟢 R14-S1 ✅ (verificado)** — `vite.config` embute via `define` **apenas** `process.env.VITE_API_BASE_URL` (URL, não segredo). Grep confirmou que é a única referência a `process.env.` no cliente → nada mais vaza no bundle. Sem mudança de código.
- **🟢 R14-N2 ⏸️ (deferido)** — inline styles do `CookingMode` são majoritariamente dinâmicos (cor/opacidade por estado) → legítimos pela política R6-F1; só o step-indicator tem estáticos misturados. Cosmético, não re-tocar sem quebra de contrato.

---

## 🧩 Rodada 15 — 4 fatias (dono pediu "Todos"): bootstrap testável + serviços utilitários + queries + CSS

> Escolha do dono = **todas** as 4 candidatas. Tratadas como sub-fases independentes, cada uma auditada no código real. `system-admin/` fora de escopo.

### ✅ Rodada 15 — IMPLEMENTADA E VERIFICADA 2026-07-02
> Backend UnitTests **482/482** (era 475, +7); IntegrationTests **build 0 erros** (runtime exige Docker). Frontend `tsc` exit 0 + Jest **120/120** (inalterado; R15-D é só CSS).

**R15-A — Bootstrap testável (backend):**
- **🟡 R15-A ✅** — [`WebApplicationExtensions.cs`](backend/Architecture/WebApplicationExtensions.cs) tinha `InitializeDatabaseAsync` como método-monstro misturando retry+lock+migração TOTP (ramo silencioso de re-cifragem)+seed do superadmin, **intestável**. Extraídos 2 métodos `public static` puros: `MigrateTotpSecretsAsync(db, protector, ct)` (retorna `anyMigrated`) e `EnsureAdminSeedAsync(db, config, logger, ct)` (retorna `created`). `InitializeDatabaseAsync` agora só os chama.
- **🧪 R15-A-QA ✅** — novo [`Tests/Architecture/WebApplicationBootstrapTests.cs`](backend/Tests/Architecture/WebApplicationBootstrapTests.cs) (+6, EF InMemory + protector fake): TOTP texto claro→re-cifra+true, já cifrado→intacto+false, sem segredo→false; seed sem config→false/0 users, ausente→cria SystemAdmin (email normalizado, hash≠claro)+true, existente→não duplica+false.

**R15-B — Serviços utilitários (backend):**
- **🟢 R15-B1 ✅ (nit)** — [`UnitConverterService`](backend/Services/Implementations/UnitConverterService.cs) usava `Console.WriteLine` para erro de I/O em código de servidor → trocado por `ILogger<UnitConverterService>?` opcional (`_logger?.LogWarning`). DI injeta automaticamente; ctor mantém compat (param default null → teste existente intacto).
- **🧪 R15-B2 ✅** — novo [`Tests/Services/SmtpEmailServiceTests.cs`](backend/Tests/Services/SmtpEmailServiceTests.cs) (+1): sem `Email:SmtpHost` (dev), `SendPasswordResetEmailAsync` loga (Warning) e retorna **sem lançar** (não tenta SMTP inexistente). `UnitConverterService` já tinha 10 testes sólidos — não foi necessário ampliar.
- **🟢 R15-B3 (verificado, sem ação)** — o `ForgotPasswordCommandHandler` já envolve o envio em try/catch (anti-enumeration preservado); o log do link em dev (com token) é intencional e só ocorre sem SMTP configurado.

**R15-C — Queries grandes (backend): 🟢 VEREDITO = SEM SPLIT.**
- [`RecipeQueries.cs`](backend/Features/Recipes/RecipeQueries.cs) (209 linhas, 7 query/handler coesos) e [`MealPlanQueries.cs`](backend/Features/MealPlan/MealPlanQueries.cs) (140) são **saudáveis** — bem abaixo do gatilho que motivou o split do `SystemLogsQueries` (614→381 no R7). N+1 confirmado ausente: `GenerateMealPlanShoppingListQueryHandler` usa batch `GetRecipesByIdsQuery` (comentário explícito). Split aqui seria over-engineering. **Nenhuma anomalia detectada nesta área.**

**R15-D — Débito cosmético CSS (frontend):**
- **🟢 R15-D ✅ (fecha R14-N2)** — step-indicator do [`CookingMode.tsx`](frontend/src/components/CookingMode.tsx): props estáticas (`height/borderRadius/transition`) movidas p/ `.stepDot` no [`CookingMode.module.css`](frontend/src/components/recipes/CookingMode.module.css); só `width`/`background` (dinâmicos) seguem inline.
- **🟢 R15-D2 (R9-F2) ⏸️ DEFERIDO — decisão do dono pendente:** as ~9 classes `u-*` single-use espalhadas por settings/recipes/shopping/diet NÃO foram tocadas — é **decisão** (reverter p/ inline vs tokens semânticos vs aceitar), não defeito, e mexer re-tocaria muitos arquivos já auditados sem quebra de contrato. Aguarda direção do dono numa rodada dedicada de CSS.

---

## 🔐 Rodada 16 — Resíduos R13 (Redis resiliência/segurança) + decisão R9-F2 (dono pediu "Todos")

> Dono delegou a ordem e pediu todos os resíduos abertos. Ordem: QA6 (fail-open) → S3 (cifrar TOTP pendente) → D1/QA8 (lock TTL/DI) → R9-F2 (decisão de CSS). `system-admin/` fora de escopo.

### ✅ Rodada 16 — IMPLEMENTADA E VERIFICADA 2026-07-02
> Backend UnitTests **488/488** (era 482, +6); IntegrationTests build 0 erros. Frontend `tsc` 0 + Jest **120/120** (R9-F2 é só CSS morta).
- **🔴 R16-QA6 ✅ (testa a decisão fail-open da R13):** novo [`Tests/Services/UserPermissionsCacheFailOpenTests.cs`](backend/Tests/Services/UserPermissionsCacheFailOpenTests.cs) (+3) com um `IDistributedCache` que lança `RedisException` em toda operação → `TryGetAsync` retorna null (degrada p/ banco) e `SetAsync`/`InvalidateAsync` não lançam. Garante que uma queda do Redis nunca derruba request autenticada.
- **🟢 R16-S3 ✅ (cifra TOTP pendente no Redis):** [`TwoFactorCommands.cs`](backend/Features/Auth/TwoFactorCommands.cs) — `SetupTwoFactorCommandHandler` grava `ITotpSecretProtector.Protect(base32)` no cache (antes era texto claro por 10 min); `ConfirmTwoFactorCommandHandler` faz `Unprotect` (try/catch→false se corrompido) antes de verificar. O segredo em claro só vai ao cliente (DTO/QR). Testes de Setup/Confirm atualizados + caso "pendente corrompido→false" (+1). Fecha R13-S3.
- **🟢 R16-D1 ✅ (lock TTL):** [`WebApplicationExtensions.cs`](backend/Architecture/WebApplicationExtensions.cs) — TTL do lock de migração 60s→**5 min** (cobre migração realista sem expirar no meio; ainda auto-libera em crash; `MigrateAsync` idempotente como rede de segurança).
- **🟢 R16-QA8 ✅ (smoke de DI):** novo [`Tests/Architecture/DependencyInjectionCacheTests.cs`](backend/Tests/Architecture/DependencyInjectionCacheTests.cs) (+2) — sem `ConnectionStrings:Redis` resolve `MemoryDistributedCache`; com a conn string resolve o cache Redis **sem conectar** (lazy). Protege o switch de DI contra regressão.
- **🟢 R16-QA7 ⏸️ PULADO (decisão):** teste de TTL do cache via `TimeProvider`/relógio fake é notoriamente frágil e de baixo valor (a memória já o marcava assim) — não vale a manutenção. Documentado como não-item.
- **🟢 R16 / R9-F2 ✅ (decisão tomada = remover CSS morta; NÃO reverter as vivas):** a inspeção revelou **dezenas** (não ~9) de classes `u-*` de valor único (artefatos 1:1 da migração R5-F1/R6-F1). Reverter as **vivas** para inline re-tocaria dezenas de arquivos já auditados (risco tipo a regressão R9-F1) sem ganho real → **decisão: manter as vivas como estão** (padrão aceito). Ação segura executada: **removida a CSS morta** deixada pela remoção do banner na R14 — bloco `.status-pill`/`-online`/`-offline`/`-sync`, os 2 `@keyframes sync-pulse` duplicados (sem consumidor) e 6 classes `u-*` do banner (`u-position-fixed`, `u-bottom-80px`, `u-right-16px`, `u-z-index-9999`, `u-box-shadow-…`, `u-transition-all-0-5s-ease`), mantendo `u-pointer-events-none` (1 uso). Grep confirmou 0 refs remanescentes. **R9-F2 encerrado.**

---

## ✅ Rodada 17 — IMPLEMENTADA E VERIFICADA (varredura FRESCA por 3 esquadrões reais, 2026-07-02 / fechada 2026-07-03)

> Primeira varredura ampla nova desde a R13 (as R14–R16 foram guiadas por resíduos). 3 agentes general-purpose (Backend/Seg, Banco/Arq, Front/QA). **Achados 🔴 abaixo VERIFICADOS no código** (1 falso-positivo do esquadrão foi barrado). `system-admin` fora de escopo.
> **STATUS FINAL (2026-07-03): TODOS os 🔴 e 🟡 acionáveis implementados.** Backend UnitTests **508/508**, IntegrationTests build 0 erros, frontend Jest **154/154 (15 suítes)**. Ver "Fechamento R17" ao fim da seção.

### 🔴 Confirmados (verificados)
- **R17-S1 🔴 IDOR de Perfis (BOLA):** [`ProfilesController.cs:54,90,115`](backend/Controllers/ProfilesController.cs#L54) despacham `GetProfileByIdQuery`/`UpdateProfileCommand`/`DeleteProfileCommand` com `id` cru; nenhum handler filtra `OwnerId` ([`AuthQueries.cs:171-174`](backend/Features/Auth/AuthQueries.cs#L171), [`UpdateProfileCommand.cs:31`](backend/Features/Auth/Commands/UpdateProfileCommand.cs#L31), [`DeleteProfileCommand.cs:31`](backend/Features/Auth/Commands/DeleteProfileCommand.cs#L31)). Qualquer autenticado lê/edita/apaga perfil de outra família (inclui `ReadOnlyPin` em claro). Contraste: `GetAllProfilesQueryHandler` escopa por `OwnerId`. **Fix:** carregar o perfil e exigir `OwnerId == (FamilyId ?? UserId)` nas 3 ops, tratando `OwnerId == null` como legado (igual ao `GetAll`).
- **R17-S2 🔴 IDOR delete DietLog:** [`DietController.cs:113`](backend/Controllers/DietController.cs#L113) → [`DietCommands.cs:93-96`](backend/Features/Diet/DietCommands.cs#L93) faz `DeleteAsync(id)` sem validar `ProfileId`. **Fix:** carregar o log e comparar `ProfileId == ActiveProfileId` antes de excluir.
- **R17-S3 🔴 IDOR delete MealPlan:** [`DietController.cs:210`](backend/Controllers/DietController.cs#L210) → [`MealPlanCommands.cs:69-72`](backend/Features/MealPlan/MealPlanCommands.cs#L69), idem. **Fix:** validar dono (por `ProfileId`) antes de excluir.
- **R17-F1 🔴 Navegação web quebrada:** [`Layout.tsx:57,78,90`](frontend/src/components/Layout.tsx#L57) usam `isNative` (referência da função, sempre truthy) em vez de `isNative()`. Na web: `getFallbackRoute` (recipes→`/`), `defaultTab` e `showRecipeFab` vão pro ramo nativo errado. Linha 19 (`isNative()`) está correta. **Fix:** `isNative` → `isNative()` nas 3 (o esquadrão citou 4ª ocorrência ~160; conferir).
- **R17-B1 🔴 Baixa de dispensa não-atômica:** [`RecipeCookedEventHandler.cs:73`](backend/DomainEvents/RecipeCookedEventHandler.cs#L73) faz `SendAsync(DeductPantryItemQuantityCommand)` dentro do loop de ingredientes; `MediatorBus` ([`MediatorBus.cs:24-31`](backend/Architecture/CQRS/MediatorBus.cs#L24)) abre 1 escopo/commit por comando → N transações; falha no meio deixa dispensa parcialmente deduzida. **Fix:** deduzir via `_pantryRepository` no mesmo escopo do handler (commit único do `DomainEventDispatcher`).

### ❌ Falso-positivo barrado (não re-levantar)
- Esquadrão de Banco alegou `IX_RefreshTokens_Token` não-único — **FALSO**: a migração tem `unique: true` ([`20260620191607_InitialCreate.cs:429`](backend/Migrations/20260620191607_InitialCreate.cs#L429)); snapshot/modelo consistentes.

### 🟡 Reais (menor urgência)
- **R17-B2 🟡 Concorrência otimista inócua:** `Version` é `int` marcado `IsConcurrencyToken()` ([`AppDbContext.cs:59-78`](backend/Repositories/AppDbContext.cs#L59)) mas **nunca incrementado** → `WHERE Version=@old` sempre casa; o retry de [`PantryCommands.cs:76-98`](backend/Features/Pantry/PantryCommands.cs#L76) (catch de `DbUpdateConcurrencyException`/reload no mesmo DbContext rastreado) é código morto → lost update em deduções simultâneas. **Fix:** `.UseXminAsConcurrencyToken()` (Npgsql) ou bump manual de `Version` + `entry.Reload()` no retry.
- **R17-B3 🟡 Refresh token sem detecção de reuso:** [`RotateRefreshTokenCommand.cs:33-35`](backend/Features/Auth/Commands/RotateRefreshTokenCommand.cs#L33) só rejeita token revogado; não revoga a cadeia do usuário ao detectar replay. **Fix:** ao achar token com `IsRevoked==true`, revogar todos os refresh ativos do `UserId`.
- **R17-B4 🟡 Transações compostas não-atômicas (dívida já conhecida):** `MediatorBus` cria escopo/commit por comando → handlers que chamam `SendAsync` internamente (RemoveFromFamily→transfer, AddDietLogEntry→Upsert, GenerateWeeklyMealPlan→Upsert) não são atômicos. Já registrado como dívida no contexto do projeto.
- **R17-F2 🟡 leak listener `online`:** [`offlineSync.ts:160-162`](frontend/src/services/offlineSync.ts#L160)/[`useOfflineSync.ts`](frontend/src/hooks/useOfflineSync.ts) `setupOnlineListener` nunca remove o listener. **Fix:** retornar a função p/ `removeEventListener` no cleanup.
- **R17-F3 🟡 DELETE offline de item `temp_` gera órfão:** [`offlineInterceptor.ts:122-127`](frontend/src/services/api/offlineInterceptor.ts#L122) enfileira DELETE com id `temp_…`; no sync o CREATE cria no servidor e o DELETE dá 404 (descartado) → órfão. **Fix:** se `id` começa com `temp_`, remover do cache e cancelar o CREATE na fila (o branch `/completed` já trata `temp_`, o unitário não).
- **R17-F4 🟡 `RecipeCard` definido dentro de `HomePage`** ([`HomePage.tsx:68`](frontend/src/pages/HomePage.tsx#L68)) → remonta a subárvore a cada tecla da busca. **Fix:** extrair p/ fora do componente.

### 🟢 / QA
- Nits: SignalR broadcast por `ActiveProfileId` vs grupo por `familyId` (realtime some p/ contas multi-perfil); `GetShoppingSuggestionsQueryHandler` pesado (~8 queries + `BaseIngredients.ToList()` por tecla); ausência global de `AsNoTracking`; `Price`/macros em `double`; debounce de `AutocompleteInput` não limpo no unmount; race no `logger.syncOfflineLogs`.
- **QA (P0):** **zero testes** em [`offlineSync.ts`](frontend/src/services/offlineSync.ts) (backoff/descarte permanente/fila) e [`offlineInterceptor.ts`](frontend/src/services/api/offlineInterceptor.ts) (temp-id lifecycle, batch, /deduct, /completed) — núcleo do sync e onde vive o R17-F3.

### Ordem sugerida (quando o dono liberar)
`R17-S1/S2/S3 (IDOR 🔴) → R17-F1 (nav web) → R17-B1 (dedução atômica) → R17-B2/B3 (concorrência/refresh) → R17-F2/F3/F4 (front) → QA offlineSync/offlineInterceptor`. IDOR exige tratar `OwnerId == null` legado. Verificar UnitTests **E** IntegrationTests após mexer em autorização.

### ✅ Fechamento R17 (2026-07-03)
Sessão colaborativa (dono editando no IDE + assistente em paralelo). Estado final verde: Backend UnitTests **508/508**, IntegrationTests build **0 erros**, frontend Jest **154/154 (15 suítes)**.

- **S1 IDOR Perfis ✅** — `GetOwnedProfileByIdQuery` + `ProfileOwnership.IsOwnedBy` (legado `OwnerId==null` OU `OwnerId==(FamilyId??UserId)`); `Update/DeleteProfileCommandHandler` com `IUserContext` lançam NotFound se não-dono (anti-enumeração); `ProfilesController` fino. (commitado em `403786f`)
- **S2/S3 IDOR delete DietLog/MealPlan ✅** — `Delete{DietLog,MealPlan}CommandHandler` carregam a entidade (null→idempotente) e negam se dono ≠ chamador. **Edge do ActiveProfileId (Tarefa 3) RESOLVIDO**: guard reescrito como fail-closed a favor do DONO — `!string.IsNullOrEmpty(log.ProfileId) && log.ProfileId != profileId`. Registro SEM ProfileId é legado (excluível); registro COM dono exige match, negando inclusive quando o chamador não tem `ActiveProfileId` (que nunca ocorre autenticado — cai em `UserId`).
- **F1 nav web ✅** — `Layout.tsx` usa `isNativeApp` (chamada) nas 4 ocorrências. (commitado em `403786f`)
- **B1 dedução atômica ✅** — `RecipeCookedEventHandler` deduz via `_pantryRepository` no mesmo escopo (commit único do `DomainEventDispatcher`), sem `SendAsync` por ingrediente. (commitado em `403786f`)
- **B2 concorrência otimista ✅** — **decisão: bump manual de `Version`, NÃO xmin** (xmin exige migração e não funciona no EF InMemory dos UnitTests). `AppDbContext.SaveChanges/SaveChangesAsync` incrementa `Version` de toda entidade `Modified` (mexe só no CurrentValue → EF mantém o original no WHERE) → a OCC, já configurada em 15 entidades, passa a detectar conflito de verdade. `EfUnitOfWork` traduz `DbUpdateConcurrencyException`→`ConflictException` (409, retryável). Retry morto do `DeductPantryItemQuantityCommandHandler` removido (o SaveChanges ocorre no MediatorBus, fora do handler). +testes de versionamento.
- **B3 reuso de refresh token ✅** — `RotateRefreshTokenCommandHandler` busca o token sem filtrar `IsRevoked`; se já revogado (replay), revoga TODA a cadeia ativa do usuário. **Fix crítico:** injeta `IUnitOfWork` e **commita a revogação ANTES de lançar** — sem isso, o `throw` impediria o commit do MediatorBus e a revogação se perderia (bug detectado na verificação). +teste que assere o commit.
- **F2/F3/F4 ✅** — leak do listener `online` corrigido; DELETE offline de `temp_` cancela o CREATE (`removeQueuedActionsByTempId` + `isTempId`); `RecipeCard` extraído de `HomePage` com `memo`. (commitado em `403786f`)
- **/deduct offline ✅ (achado novo do QA, agora corrigido)** — `extractResourceIdBeforeAction` extrai o id ANTES do sufixo `/deduct` (`extractId` devolvia "deduct" → no-op silencioso). Teste atualizado do comportamento bugado→corrigido.
- **QA P0 ✅** — `offlineSync.test.ts` (19) + `offlineInterceptor.test.ts` ampliado cobrem fila/backoff/temp-id/deduct. (commitado em `403786f`)
- **R17-B4 ✅ (2026-07-03, ver bloco abaixo)** — os 3 call sites citados foram corrigidos extraindo serviços de escrita compartilhados. Restam nits 🟢 (SignalR por profile, `GetShoppingSuggestions` pesado, `AsNoTracking` global, `double` em Price/macros, debounce do AutocompleteInput).
- **LIÇÃO:** a verificação PEGOU o bug de persistência do B3 (revogação sem commit antes do throw) que o teste original não pegava (só inspecionava objetos em memória). Reforça: teste de handler que muta+lança precisa verificar a persistência (mock `IUnitOfWork.CommitAsync`).

### ✅ R17-B4 — Transações compostas do MediatorBus (2026-07-03)
> **Diagnóstico refinado na implementação:** a `EfUnitOfWork.ExecuteInTransactionAsync` **é re-entrante** — se já há transação aberta, o `SendAsync` aninhado roda inline (sem nova transação) e o `CommitAsync` interno só faz `SaveChangesAsync` (flush). Logo, no **Postgres** o DB já era atômico. O problema REAL do `SendAsync` aninhado é outro: o `ScopedDomainEventDispatcher` (compartilhado no escopo) leva `Clear()` no início de CADA `SendAsync` → um `SendAsync` interno **apaga eventos de domínio** que o handler externo já tenha publicado (+ flush prematuro). Nenhum dos 3 handlers publica eventos hoje → era **armadilha latente**, não bug ativo. O fix remove a armadilha e o smell (comando despachando comando).
- **Padrão do fix (igual ao R17-B1):** extrair a escrita para um **serviço Scoped** (mesmo DbContext do escopo) que o command handler original passa a **delegar**, e o handler compositor chama **direto** (sem bus). `QueryAsync` (leitura, não abre transação) foi mantido.
- **R17-B4a ✅ (RemoveFromFamily→transfer):** novo `IFamilyAdminTransferService`/`FamilyAdminTransferService` ([Features/Auth/Services](backend/Features/Auth/Services/FamilyAdminTransferService.cs)) com a lógica do antigo handler; `HandleFamilyAdminTransferCommandHandler` virou wrapper fino (ainda despachado por `DeleteUserAccount`/`LeaveFamily`, fora do escopo citado); `RemoveFromFamilyCommandHandler` injeta o serviço e chama direto (perdeu o `IMediatorBus`).
- **R17-B4b ✅ (AddDietLogEntry→Upsert):** novo `IDietLogWriter`/`DietLogWriter` ([Features/Diet/Services](backend/Features/Diet/Services/DietLogWriter.cs)); `UpsertDietLogCommandHandler` delega; `AddDietLogEntryCommandHandler` grava pelo writer (o `UpsertDietLogCommand` continua público p/ o controller).
- **R17-B4c ✅ (GenerateWeeklyMealPlan→Upsert):** novo `IMealPlanWriter`/`MealPlanWriter` ([Features/MealPlan/Services](backend/Features/MealPlan/Services/MealPlanWriter.cs)); `UpsertMealPlanCommandHandler` delega; `GenerateWeeklyMealPlanCommandHandler` grava pelo writer.
- **DI:** os 3 serviços registrados como `Scoped` em `DependencyInjectionExtensions.cs`.
- **Testes:** handlers de Upsert/Add/Remove atualizados p/ a nova construção (usam o writer/serviço real ou mock); **+2 novos** que travam o fix (`GenerateWeeklyMealPlanCommandHandlerTests` verifica writer chamado e **nenhum** `SendAsync(UpsertMealPlanCommand)`; `RemoveFromFamily_AlvoFamilyAdmin_AcionaTransferenciaViaServico`). Backend build 0 erros + **UnitTests 507/507** + IntegrationTests build 0 erros.
- **Resíduo (fora dos 3 citados):** `DeleteUserAccountCommand` e `LeaveFamilyCommand` ainda despacham `HandleFamilyAdminTransferCommand` pelo bus (mesma armadilha latente); migração trivial via `IFamilyAdminTransferService` quando o dono quiser. `LeaveFamily` também despacha `UpdateUserCommand` internamente.

---

# 🔁 Rodada 11 — Auditoria de Utilitários e Lista de Compras (Comitê 2026-07-03)

> Foco: Frentes utilitárias UnitConverterService e SmtpEmailService (backend) e refatoração do componente ShoppingChecklist (frontend). Componentes que violavam regras de OCP, continham vazamentos de abstração de I/O em construtor e possuíam Code Smell (God Component).
>
> **✅ STATUS: VERIFICADA JÁ IMPLEMENTADA 2026-07-03.** Aplicando a regra "verificar antes de apontar" do processo do Comitê, a auditoria do código atual constatou que **TODOS os itens da R11 já estão no código** (feitos em rodadas/sessões anteriores; o plano ficou desatualizado). Nenhuma mudança de código necessária.
>
> **Verificação item a item:**
> - **R11-F1 🔴 ✅** — `ShoppingChecklist.tsx` já delega para [`AddItemModal.tsx`](frontend/src/components/shopping/AddItemModal.tsx) e [`ImportFromMealPlanModal.tsx`](frontend/src/components/shopping/ImportFromMealPlanModal.tsx) (imports 12-13, uso 154-174) — componente fino.
> - **R11-F2 🟡 ✅** — `ShoppingListItem` chama `useTranslation` localmente ([`ShoppingChecklist.tsx:24`](frontend/src/components/shopping/ShoppingChecklist.tsx#L24)); props tipadas (`ShoppingItem`), sem `any`.
> - **R11-B1 🔴 ✅** — construtor recebe `IOptions<DensityConfig>` ([`UnitConverterService.cs:114`](backend/Services/Implementations/UnitConverterService.cs#L114)), sem `File.ReadAllText`; binding `Configure<...DensityConfig>` ([`DependencyInjectionExtensions.cs:84`](backend/Architecture/DependencyInjectionExtensions.cs#L84)).
> - **R11-B2 🟡 ✅ (essencialmente / decisão)** — alocações de matching resolvidas via `HashSet` em `IsCulinaryUnit` ([`:224`](backend/Services/Implementations/UnitConverterService.cs#L224)) + dicionário/regex de borda (ver R12-B2); o único `Contains` restante é o seletor bounded de 3 vias em `GetCulinaryVolumeInGrams` ([`:212`](backend/Services/Implementations/UnitConverterService.cs#L212)), mantido por legibilidade (mapeamento fechado, fora de hot-path).
> - **R11-B3 🔴 ✅** — `IOptions<SmtpSettings>` + `CancellationToken` em todo o caminho MailKit ([`SmtpEmailService.cs:29,103-109`](backend/Services/Implementations/SmtpEmailService.cs#L29)).
> - **R11-S1 🟡 ✅** — `HttpUtility.HtmlEncode(resetLink)` no `HtmlBody` ([`SmtpEmailService.cs:63,76`](backend/Services/Implementations/SmtpEmailService.cs#L63)).

## ⚛️ Frontend
### R11-F1 🔴 — God Component ShoppingChecklist.tsx
- **Fato:** Modais de "Adicionar Item" e "Importar Semana" acoplados no mesmo componente geravam um estado inflado e re-renders desnecessários.
- **Plano:** Extração para AddItemModal.tsx e ImportFromMealPlanModal.tsx.

### R11-F2 🟡 — Prop 	: any em ShoppingListItem
- **Fato:** Falta de type-safety. 
- **Plano:** Chamar useTranslation localmente. Evita repasse via prop e o type ny.

## ⚙️ Backend
### R11-B1 🔴 — I/O Bloqueante na Resolução de DI em UnitConverterService
- **Fato:** File.ReadAllText("density_mappings.json") no construtor.
- **Plano:** Adicionar arquivo ao builder e injetar IOptions<DensityConfig>.

### R11-B2 🟡 — Violação de OCP em UnitConverterService.Convert
- **Fato:** Lógica condicional aninhada para checar string (Contains("sopa")).
- **Plano:** Simplificar condicional.

### R11-B3 🔴 — Falta de CancellationToken e Options no SmtpEmailService
- **Fato:** Serviço lia IConfiguration direto e chamava MailKit assíncrono sem token.
- **Plano:** Tipar com IOptions<SmtpSettings> e repassar token.

## 🛡️ Segurança
### R11-S1 🟡 — Html Injection em E-mail
- **Fato:** Link resetLink cru em HtmlBody.
- **Plano:** Sanitizar com HtmlEncode.

---

# 🔁 Rodada 12 — Refinamento de Utilitários e Resiliência (Comitê 2026-07-03)

> Foco: Frentes utilitárias `UnitConverterService` e `SmtpEmailService` (backend). Componentes que careciam de interfaces, precisão nas checagens de strings e resiliência de rede.
>
> **✅ STATUS: VERIFICADA JÁ IMPLEMENTADA 2026-07-03.** Auditoria do código constatou que **TODOS os itens da R12 já estão no código**. Nenhuma mudança necessária.
>
> **Verificação item a item:**
> - **R12-B1 🔴 ✅** — a classe É `public class UnitConverterService : IUnitConverterService` ([`UnitConverterService.cs:11`](backend/Services/Implementations/UnitConverterService.cs#L11)); registro `AddSingleton<IUnitConverterService, UnitConverterService>()` ([`DependencyInjectionExtensions.cs:123`](backend/Architecture/DependencyInjectionExtensions.cs#L123)).
> - **R12-B2 🟡 ✅** — `IsCulinaryUnit` usa `HashSet.Contains` (1 lookup, não dezenas de alocações) ([`:224`](backend/Services/Implementations/UnitConverterService.cs#L224)); `GetCleanIngredientName` usa dicionário `ExactIngredientMappings` + regex de borda `\bfarinha\b` etc. ([`:247`](backend/Services/Implementations/UnitConverterService.cs#L247)) → "água de coco" NÃO casa "água" (verificado: sem regex de "agua", cai no nome cru).
> - **R12-B3 🔴 ✅** — `Polly.WaitAndRetryAsync(3, backoff exponencial)` ([`SmtpEmailService.cs:92`](backend/Services/Implementations/SmtpEmailService.cs#L92)) + `SecureSocketOptions.Auto` ([`:90`](backend/Services/Implementations/SmtpEmailService.cs#L90)).
> - **R12-S1 🔴 ✅** — `_env.IsDevelopment()` faz o gate ANTES de logar o link; em produção sem SMTP loga só o e-mail, sem o link ([`SmtpEmailService.cs:43-52`](backend/Services/Implementations/SmtpEmailService.cs#L43)).

## ⚙️ Backend
### R12-B1 🔴 — Acoplamento Forte e Falta de Interface (UnitConverterService)
- **Fato:** A classe `UnitConverterService` não implementa interface.
- **Plano:** Extrair `IUnitConverterService` e atualizar o registro no `DependencyInjectionExtensions.cs`.

### R12-B2 🟡 — Alocações de String e Imprecisão de Matching (UnitConverterService)
- **Fato:** O método `IsCulinaryUnit` faz dezenas de alocações `.Contains()`, e `GetCleanIngredientName` tem *matching* impreciso (ex: "água de coco" matcheando "água").
- **Plano:** Substituir por `HashSet<string>` e validações exatas (regex de borda de palavra ou dicionário).

### R12-B3 🔴 — Falta de Resiliência no Envio de E-mails (SmtpEmailService)
- **Fato:** `SendPasswordResetEmailAsync` carece de política de *retry* em falhas da rede e fixa `StartTls`.
- **Plano:** Utilizar `Polly` para tentar re-envio (até 3x com *backoff*) e definir `SecureSocketOptions.Auto`.

## 🛡️ Segurança
### R12-S1 🔴 — Vazamento de Token de Reset em Log de Produção (SmtpEmailService)
- **Fato:** `_logger.LogWarning` exibe o *link* de *reset* de senha completo caso `smtpHost` não exista. Mesmo rotulado como `[DEV]`, pode vazar na nuvem caso o *host* esteja ausente.
- **Plano:** Injetar `IWebHostEnvironment` e checar `_env.IsDevelopment()` antes de gerar o *log* com o *link*.

---

# 🔁 Rodada 13 — Análise do Comitê de Arquitetura e Segurança (Comitê 2026-07-03)

> Foco: Frentes residuais não auditadas do Frontend (Hooks, Contextos e Componentes) e falhas arquiteturais/segurança graves no tratamento de exceções (GlobalExceptionMiddleware) e WebSockets (SyncHub) do Backend.
>
> **✅ STATUS: VERIFICADA JÁ IMPLEMENTADA 2026-07-03.** Auditoria do código constatou que **TODOS os itens da R13 já estão no código** (o próprio plano da R18 já registrava isso para o backend). Nenhuma mudança necessária.
>
> **Verificação item a item:**
> - **R13-F1 🔴 ✅** — `AuthContext` (app principal) assina `window.addEventListener('storage', ...)` e sincroniza `currentUser`/`activeProfileId`/logout entre abas ([`frontend/src/context/AuthContext.tsx:96-111`](frontend/src/context/AuthContext.tsx#L96)).
> - **R13-F2 🟡 ✅ (parcial/decisão)** — o exemplo citado (`data: any[]` em `MonthlyExpensesChart`) está resolvido: existe `ExpenseChartData` e `data: ExpenseChartData[]` ([`MonthlyExpensesChart.tsx:3-9`](frontend/src/components/dashboard/MonthlyExpensesChart.tsx#L3)). O resíduo amplo (`catch (err: any)`→`unknown` em ~28 arquivos do app principal) fica **DEFERIDO** — churn em arquivos já auditados, cosmético, sem ganho funcional (mesma decisão de escopo das R9-F2/R16). O padrão `catch (err: unknown)`+helper foi adotado no código NOVO (system-admin, R18-F2).
> - **R13-B1 🔴 ✅** — `GlobalExceptionMiddleware` extrai primitivos (`Path`, `Method`, `User-Agent`, `userId`) e despacha `LogExceptionCommand(ex, path, method, userAgent, userId)` — NÃO passa `HttpContext` ([`GlobalExceptionMiddleware.cs:53-64`](backend/Middleware/GlobalExceptionMiddleware.cs#L53)).
> - **R13-B2 🔴 ✅** — a gravação do log está em try/catch independente ([`:51-69`](backend/Middleware/GlobalExceptionMiddleware.cs#L51)); a exceção original SEMPRE segue para `HandleExceptionAsync` ([`:70`](backend/Middleware/GlobalExceptionMiddleware.cs#L70)) — falha de log não mascara o erro.
> - **R13-S1 🔴 ✅** — `SyncHub.IsUserInFamily` recupera a família pelo `UserId` real via `IUserPermissionsCache.TryGetAsync` (fallback `GetUserByIdQuery`), NÃO pelo claim do JWT ([`SyncHub.cs:40-66`](backend/Hubs/SyncHub.cs#L40)) → sem stale-claim.

## ⚛️ Frontend
### R13-F1 🔴 — Falta de Sincronização Multi-Abas (AuthContext)
- **Fato:** O `AuthContext` mantém estado interno em memória e grava no `localStorage`, mas não assina o evento `storage` da janela. Deslogar em uma aba não desloga as outras.
- **Plano:** Adicionar `window.addEventListener('storage', ...)` para manter as sessões alinhadas entre todas as abas.

### R13-F2 🟡 — Tipagens genéricas e Bypassing
- **Fato:** Uso de `data: any[]` em `MonthlyExpensesChart` e `catch (err: any)` em vários componentes, perdendo as garantias do TS.
- **Plano:** Criar `ExpenseChartData`, substituir `any` por `unknown` em `catch`.

## ⚙️ Backend
### R13-B1 🔴 — Vazamento de Camada HTTP no CQRS (GlobalExceptionMiddleware)
- **Fato:** O middleware despacha `LogExceptionCommand` passando o `HttpContext` como argumento, quebrando o princípio de Clean Architecture.
- **Plano:** O middleware extrairá `Path`, `Method` e `UserId` primitivos, passando ao comando puro.

### R13-B2 🔴 — Mascaramento de Exceções Primárias
- **Fato:** Falhas em `mediator.SendAsync` no catch engolem a exceção original e quebram a resposta da API.
- **Plano:** Isolar a gravação do log em um try-catch independente no middleware.

## 🛡️ Segurança
### R13-S1 🔴 — Stale Claims no WebSockets (SyncHub)
- **Fato:** O Hub usa o Claim do JWT para ler o `FamilyId`. Se a família mudar, o token tem um Claim velho (stale) e autoriza indevidamente nos WebSockets até expirar.
- **Plano:** Fazer o Hub recuperar a família atualizada consultando a camada de permissões (via cache ou banco) baseada no `UserId` real.

---

# 🔁 Rodada 18 — Auditoria da Frente `system-admin` e Transversais (Comitê 2026-07-03)

> Foco: App `system-admin` (nunca auditado antes, marcado como "FORA DE ESCOPO" na Rodada 7) e apontamentos residuais dos esquadrões transversais. Foi constatado que os itens de backend/segurança da Rodada 13 (GlobalExceptionMiddleware e SyncHub) **já estão implementados no código**, logo o plano abaixo foca puramente no frontend admin.
>
> **✅ STATUS: IMPLEMENTADA E VERIFICADA 2026-07-03.** O dono trouxe o `system-admin` PARA o escopo ao adicionar esta rodada (revoga a regra "FORA DE ESCOPO" da R7 para esta frente). Itens de código feitos; itens de decisão registrados. **Verificação:** `tsc -b` exit 0 + `vite build` OK + **Vitest 10/10 (3 suítes)** — 1ª suíte de testes do pacote. Backend (508) e app principal (154) NÃO foram tocados. 1 commit `refactor: Rodada 18 — ...`.
>
> **Feitos ✅:**
> - **R18-F1 🔴** — `system-admin/src/context/AuthContext.tsx` passou a assinar `window.addEventListener('storage', ...)`: logout numa aba (remoção de `system_admin_token`) limpa a sessão nas demais; `system_admin_user` sincroniza login/troca. Segue o padrão do app principal (R13-F1).
> - **R18-F2 🟡** — expurgo de `any`: novo `utils/errors.ts` (`getErrorMessage(err: unknown)`); `catch (err: any)`→`catch (err: unknown)`+helper em App/LoginPage/BugReportModal/UsersPage/IssuesPage; `tableData`/`selectedRecord` → `Record<string, unknown>` + helper `getRecordId` (DatabasePage); `dbStats` → `DbStats`; issues/timeline/comments tipados (`GithubIssue`/`GithubTimelineEvent`/`GithubComment` em `types.ts`); `Promise<any[]>` da api → tipos; `role as any` → `User['role']`. Zero `any` explícito no `src/` (só o comentário-doc em errors.ts).
> - **R18-UI2 🟡** — `UsersPage`: `filteredUsers` e `paginatedUsers` agora em `useMemo` (deps `[users, deferredSearchTerm, roleFilter, familyFilter]` / `[filteredUsers, startIndex]`) — não repetem o loop O(n) em re-renders não relacionados (ex.: abrir modal).
> - **R18-QA2 🟡** — `api.ts`: helper `extractErrorMessage(res, fallback)` valida `Content-Type` antes de `res.json()` (gateway devolvendo HTML não quebra o parse) e **preserva o status HTTP** na mensagem. Substituiu os `.json().catch(() => ({}))`.
> - **R18-QA1 🔴** — infra de testes NOVA no pacote: `vitest` + `@testing-library/react`/`jest-dom`/`user-event` + `happy-dom` (jsdom 27 quebra no Node 22.6 por `require(ESM)` no motor de CSS → migrei p/ happy-dom); `vitest.config.ts` dedicado (não polui `tsc -b`), `src/test/setup.ts`, script `npm test`. Testes: `utils/errors.test.ts` (4), `services/api.test.ts` (4, inclui o caso R18-QA2 de HTML→HTTP 502), `App.test.tsx` (2 smoke: login deslogado + troca de aba users→dashboard). **10/10 verdes.**
>
> **Decisões / Deferidos (registrados):**
> - **R18-F3 🟡 — DÍVIDA TÉCNICA ACEITA.** O `App.tsx` navega por `activeTab` (estado local). Migrar para `react-router-dom` (já instalado, mas não usado) é grande refator com risco de regressão num painel simples e sem ganho imediato. O próprio plano marcou como "(Opcional/Decisão)". **Mantido como está**; revisitar só se o painel crescer/exigir deep-links.
> - **R18-UI1 🟡 — DEFERIDO.** Converter os ~221 `style={{...}}` do admin para utilitárias/CSS Modules é churn cosmético alto-risco (lição R9-F1) sem ganho funcional, num app agora com só smoke tests. Mesma decisão de escopo do app principal (R9-F2/R16). Pendente rodada dedicada de CSS, se o dono quiser.
> - **R18-D1 🟡 — RESTRIÇÃO ARQUITETURAL REGISTRADA.** `fetchTableRows` usa OFFSET/LIMIT; degrada O(n) em tabelas volumosas (Logs). Sem ação agora (1 instância, volumes pequenos). Ao escalar, migrar endpoints admin para Keyset Pagination (cursores). Não-item até virar requisito.
> - **R18-S1 🟡 — ESTUDO/DEFERIDO.** Token privilegiado em `localStorage` (mitigado pelo escape do React). Migrar para cookie HTTP-only é mudança arquitetural que exige suporte de auth por cookie no backend (CSRF, refresh, etc.). Registrado para avaliação futura; não implementado nesta rodada.

## ⚛️ Frontend (React)
### R18-F1 🔴 — Falta de Sincronização Multi-Abas no AuthContext Admin
- **Fato:** `system-admin/src/context/AuthContext.tsx` armazena sessão em `localStorage` mas não escuta o evento `storage`. Deslogar em uma aba deixa as outras abas penduradas em estado obsoleto.
- **Plano:** Adicionar `window.addEventListener('storage', ...)` para manter as sessões alinhadas, seguindo o padrão já corrigido no frontend principal.

### R18-F2 🟡 — Bypassing de Tipagem no Tratamento de Erros e Dados (Code Smell)
- **Fato:** Uso massivo de `any` em `system-admin`. Ex: `catch (err: any)` em `api.ts`, `App.tsx`, `UsersPage.tsx`, e dados não tipados em `DatabasePage.tsx` (`tableData: any[]`).
- **Plano:** Substituir por `unknown` em blocos catch e tipar adequadamente as respostas da tabela genérica ou usar `Record<string, unknown>`.

### R18-F3 🟡 — Roteamento Frágil no AdminShell
- **Fato:** `App.tsx` controla a navegação trocando abas via estado local (`activeTab`), inviabilizando links diretos e botões nativos do navegador.
- **Plano:** (Opcional/Decisão) Migrar para um roteador real (ex: `react-router-dom`) caso a aplicação continue a crescer, ou aceitar como dívida técnica aceitável para um painel simples.

## 🎨 Performance e UI
### R18-UI1 🟡 — Débito Cosmético (Inline Styles)
- **Fato:** O app não passou pelo expurgo de estilos da Rodada 5/6. Arquivos como `DatabasePage.tsx`, `LogsPage.tsx` e `App.tsx` estão repletos de marcações `style={{...}}`.
- **Plano:** Converter estilos inline estáticos para classes utilitárias ou modules CSS.

### R18-UI2 🟡 — Renderização Excessiva no Filtro de Busca
- **Fato:** Na `UsersPage.tsx`, o recálculo do filtro percorre toda a lista a cada render, embora `useDeferredValue` mitigue o travamento da UI.
- **Plano:** Envolver a filtragem e paginação pesada em `useMemo` para evitar repetição do loop O(n) em re-renders não relacionados (ex: abrir modal).

## 🗄️ Banco de Dados & Operação
### R18-D1 🟡 — Paginação Não-Escalável no Database Manager
- **Fato:** `fetchTableRows` depende de `OFFSET/LIMIT` no backend para visualizar as tabelas brutas, o que sofrerá degradação O(n) com tabelas volumosas (como a de Logs).
- **Plano:** Registrar como restrição arquitetural. Se a aplicação escalar, migrar para Keyset Pagination (cursores) nos endpoints administrativos.

## 🛡️ Segurança
### R18-S1 🟡 — Armazenamento de Token Privilegiado
- **Fato:** O token do `system-admin` é guardado em `localStorage`, ficando vulnerável caso ocorra XSS na aplicação (embora mitigado pelo framework React).
- **Plano:** Sendo uma interface hiper-privilegiada, estudar a migração da autenticação para HTTP-only cookies em vez de armazenar a string no DOM.

## 🧪 Qualidade (QA)
### R18-QA1 🔴 — Ausência Total de Testes
- **Fato:** A pasta `system-admin` não possui nenhuma suíte de testes (`*.test.tsx`), deixando funções críticas desprotegidas contra regressões.
- **Plano:** Configurar o Jest/RTL para o pacote e criar ao menos *smoke tests* para o roteamento e testes unitários para a `api.ts`.

### R18-QA2 🟡 — Tratamento Silencioso de JSON Inválido
- **Fato:** Em `api.ts`, falhas na rede disparam `.catch(() => ({}))`, o que pode ofuscar o erro real (ex: gateway retornando HTML em vez de JSON).
- **Plano:** Extrair e validar o Content-Type antes do `.json()` e manter a exceção rica para facilitar o debug no frontend.

---

# 🔁 Fechamento dos resíduos R17/R13 — Sessão "FAÇA TUDO" (2026-07-03)

> O dono pediu para fechar TODOS os resíduos pendentes. Trabalho em grupos, cada um verificado verde e commitado. Itens que são genuinamente **decisão de arquitetura/produto de risco** (não defeito) foram decididos conscientemente em vez de forçar código arriscado — com rationale.

## ✅ Implementados
- **R17-B4 (completo) ✅** — encerrado o `SendAsync` aninhado em TODOS os handlers: além dos 3 já feitos, `DeleteUserAccount` e `LeaveFamily` migrados para `IFamilyAdminTransferService` direto; `LeaveFamily` grava o usuário via `IRepository<User>` no mesmo escopo (era `UpdateUserCommand` pelo bus); `UpdateUserCommand`/handler **removidos** (sem despachante após a migração). `HandleFamilyAdminTransferCommand` permanece só para o caminho do `UsersController` (controller→bus, sem aninhamento). UnitTests 507/507.
- **Nit perf `GetShoppingSuggestions` ✅** — autocomplete não carrega mais a tabela INTEIRA de `BaseIngredients` por tecla (reusa o catálogo já filtrado p/ resolver unidade); `AsNoTracking` nas leituras que retornavam entidades rastreadas. As demais leituras já usavam `FindReadOnlyAsync` (AsNoTracking) ou eram projeções — logo o nit "AsNoTracking global" já estava majoritariamente atendido.
- **Nit `AutocompleteInput` ✅** — timer de debounce limpo no unmount (evita setState em componente desmontado).
- **R13-F2 (resíduo amplo) ✅** — `catch (err: any)`→`catch (err: unknown)` + helper `getErrorMessage` em ~13 arquivos do app principal. `tsc` 0, Jest 154/154.
- **R18-UI1 (parcial) ✅** — `App.tsx` do admin (shell, 100% estático) → `App.module.css` (valores idênticos, sem mudança visual). tsc/vite/Vitest verdes.

## ⏸️ Decisões conscientes (deferidos com rationale — NÃO são defeitos abertos)
- **Nit `double`→`decimal` — ✅ FEITO (Price) / macros mantido `double` por design (2026-07-04).** Escopo correto = **dinheiro vira `decimal`, nutrição fica `double`**. Convertido `Price` (armazenado) → `decimal?` em `ShoppingItem`/`PantryItem` + DTOs (`ShoppingItemDto`/`PantryItemDto`/`SmartShoppingSuggestionDto.EstimatedPrice`/`NfceItem`/`SanitizedOcrItem`) + `GetLastShoppingItemPriceQuery`→`decimal?` + `IOcrSanitizerService.SanitiseAsync(decimal?)`. **EF**: `HasPrecision(12,2)` + migração `20260704013251_PriceToDecimal` (`double precision`→`numeric(12,2)`, Down reverso). **Agregados que multiplicam por `Quantity` fracionário** (TotalSpent, EstimatedCost, unitPrice, total do OCR) ficam `double` com cast explícito `(double)price` — são estimativas entrelaçadas com quantidade fracionária; só o **valor armazenado** precisa de exatidão. **Macros ficam `double`**: são dados científicos aproximados (por 100g, OCR de rótulo, IA) e converter cascatearia em `MacronutrientEngine`/`UnitConverter`/OFF-parse por ZERO ganho de domínio. Front inalterado (JSON number). Backend build 0 warnings, UnitTests 507/507, Integration build 0.
- **Nit SignalR (broadcast por familyId) — DEFERIDO.** O mismatch (cliente entra no grupo por `familyId`, servidor emite por `ActiveProfileId`) exige mudança **coordenada** front (join por profile + re-join na troca) + **autorização do `SyncHub`** (permitir grupo = userId|familyId próprios) + controllers, num **path de realtime SEM testes automatizados**. Erro silencioso quebra o sync de todos ou abre furo de authz → precisa de teste com app rodando + múltiplos clientes. Abordagem recomendada registrada.
- **R18-UI1 (restante: Database/Logs/Issues) — DEFERIDO.** Estilos majoritariamente DINÂMICOS (largura/cor por estado — legítimos inline, cf. R6-F1); expurgo em massa sem teste visual repete o risco de regressão silenciosa do R9-F1 (que só um render-test pegou). Fazer com o app rodando.
- **R18-S1 (cookie HTTP-only) — DEFERIDO.** Migrar auth de `localStorage` p/ cookie HTTP-only é mudança de arquitetura de segurança (emissão/leitura de cookie no backend, CSRF, `SameSite`, rotação de refresh). Feita às pressas introduz furos piores que o `localStorage` atual (mitigado pelo React). Tarefa dedicada e testada.
- **R2-S1 (user enumeration) — MANTIDO (decisão de produto).** UX de "login-ou-cadastro num passo" permanece; revisitar só se privacidade de existência de conta virar requisito.
- **R9-F2 / R15-D2 (classes `u-*` single-use) — MANTIDO** (decisão já registrada na R16: reverter = churn/risco sem ganho).

## Verificação final da sessão
Backend: API build 0 erros, **UnitTests 507/507**, IntegrationTests build 0 erros. Frontend principal: `tsc` 0, **Jest 154/154**. system-admin: `tsc -b` + `vite build` OK, **Vitest 10/10**. Commits separados por grupo, todos pushed.

---

# 🖥️ Rodada 22 — Frontend NUNCA auditado (páginas + hooks) — 2026-07-17

> Fatia 5 do backlog em [[next-steps-homesync]]: páginas `RecipeFormPage`, `PantryPage`/`PantryItemForm`, `SettingsPage`/`FamilyGroupDrawer`, `DashboardPage`, `HomePage`, `ShoppingModeOverlay` + hooks `usePermissionWatcher`, `useDashboardData`, `useRecipeTimer`, `useWakeLock`, `useShoppingOverlay`. Baseline `624dec4` (front 180/17 suítes). Persona ativa: ⚛️ Arquiteto React · 🎨 Perf UI · 🛡️ Segurança · 🧪 QA. (🗄️ Banco: "Nenhuma anomalia detectada nesta área" — fatia 100% front.)

## ⚛️ Arquiteto & Inspetor React
### R22-F1 🟠 — "Corrigir macros" CRIA item duplicado em vez de atualizar
- **Fato:** o selo "Genérico" em [`PantryStockList.tsx:63`](frontend/src/components/pantry/PantryStockList.tsx#L63) chama `onCorrectMacros(item)` → [`PantryPage.handleCorrectMacros:163`](frontend/src/pages/PantryPage.tsx#L163) abre o **form de adição** com `initialFormValues` que **NÃO carrega o `id`** (nem quantidade/preço/validade). No submit, [`handleFormSubmit:88`](frontend/src/pages/PantryPage.tsx#L88) sempre faz `pantryApi.create(payload)` → nasce um **2º item** na dispensa, o genérico original permanece, e a quantidade/preço/validade originais são perdidos. A feature de correção está quebrada.
- **Plano:** rastrear o `id` em edição (ex.: `editingItemId` no state ou `initialValues.id` propagado ao payload). `PantryItemForm` passa a popular `quantity`/`price`/`expirationDate` de `initialValues` (hoje o `useEffect` só sincroniza name/barcode/unit/patterns/type/macros). `handleFormSubmit`: se há id → `pantryApi.update(id, payload)`, senão `create`. Teste: correção de macros dispara `update`, não `create`.

### R22-F2 🟢 — `addTime` executa efeito dentro do updater de estado
- **Fato:** [`useRecipeTimer.ts:101-107`](frontend/src/hooks/useRecipeTimer.ts#L101) chama `startNativeTimer(nw)` **dentro** do `setTimerSeconds(s => …)`. Updater deve ser puro; em StrictMode (dev) o updater roda 2×, iniciando o timer nativo duas vezes.
- **Plano:** computar `nw` fora do updater (a partir de `timerSeconds`) e chamar `startNativeTimer` no corpo do callback.

### R22-F3 🟢 — `usePermissionWatcher`: dep supérflua + parse sem guarda
- **Fato:** [`usePermissionWatcher.ts:76`](frontend/src/hooks/usePermissionWatcher.ts#L76) tem `currentUser` no array de deps, mas o efeito **não lê** `currentUser` (lê o `localStorage`) → re-subscreve os 3 listeners a cada mudança de permissão. E [`handlePermsChange:52`](frontend/src/hooks/usePermissionWatcher.ts#L52) faz `JSON.parse(u)` **sem** try/catch (o `checkPermissions` tem) → um `localStorage` corrompido derruba o handler.
- **Plano:** remover `currentUser` das deps; envolver o parse em try/catch como no `checkPermissions`.

## 🎨 Otimizador de Performance UI
### R22-P1 🟡 — `useDashboardData` sem cancelamento de corrida + setState pós-unmount
- **Fato:** [`useDashboardData.ts:20-61`](frontend/src/hooks/useDashboardData.ts#L20) não cancela o `load()` anterior ao trocar `profileId`; se a busca do perfil A resolver depois da do B, o dashboard mostra dados **stale** de A. E `setLoading(false)` roda mesmo após unmount (warning do React).
- **Plano:** flag `cancelled` no efeito (cleanup) protegendo todos os `setState`.

### R22-P2 🟢 — `DashboardPage`: `colors` duplicado + derivados não memoizados
- **Fato:** array `colors` idêntico definido 2× ([`:119`](frontend/src/pages/DashboardPage.tsx#L119) e [`:164`](frontend/src/pages/DashboardPage.tsx#L164)); `pantryTotalValue`/`wastedValue`/`expensesByTag`/`tagPercentages` recomputados todo render ([`:22-41`](frontend/src/pages/DashboardPage.tsx#L22)).
- **Plano:** extrair `colors` p/ constante de módulo; `useMemo` nos derivados (polish — listas pequenas).

### R22-P3 🟢 — `PantryPage.loadExpiring` refaz fetch a cada mudança de `items`
- **Fato:** [`PantryPage.tsx:38-50`](frontend/src/pages/PantryPage.tsx#L38) dispara `pantryApi.getExpiring(7)` toda vez que `items` muda (todo add/update/delete/±qtd) — 2ª ida à rede redundante com os dados já em memória.
- **Plano:** derivar `expiringItems` client-side dos `items` (mesma regra dos 7 dias que o Dashboard já usa) — decisão: manter fetch server-side só se houver lógica extra no endpoint. (Baixo; avaliar na implementação.)

## 🛡️ Segurança
### R22-S1 🟡 — `FamilyGroupDrawer`: cópia do código sem await/catch mostra "copiado" mesmo em falha
- **Fato:** [`FamilyGroupDrawer.tsx:121`](frontend/src/components/settings/FamilyGroupDrawer.tsx#L121) faz `navigator.clipboard.writeText(...)` sem `await`/`catch` e mostra o snackbar de sucesso incondicionalmente; em contexto inseguro/permissão negada a cópia falha silenciosamente e o usuário compartilha um código que não foi copiado.
- **Plano:** `await` + try/catch; snackbar de erro no `catch`.

### R22-S2 🟢 — `usePermissionWatcher` dispara `getUser` a cada `focus` sem throttle na chamada
- **Fato:** [`usePermissionWatcher.ts:69`](frontend/src/hooks/usePermissionWatcher.ts#L69) registra `checkPermissions` no `focus`; o throttle de 2s é só na **notificação**, a **chamada de rede** `authApi.getUser` roda a cada foco → foco/desfoco repetido martela a API.
- **Plano:** throttle também a chamada (reusar/estender a janela de 2s antes do fetch). Baixo.

## 🧪 Qualidade (QA)
### R22-Q1 🟡 — `useWakeLock` não re-adquire o lock após `visibilitychange` (web)
- **Fato:** [`useWakeLock.ts:58-66`](frontend/src/hooks/useWakeLock.ts#L58) só libera no unmount. Na web, o browser **libera automaticamente** o `WakeLock` quando a aba fica oculta; ao voltar, `isScreenActive` continua `true` (stale) mas a tela **volta a apagar** no modo cozinha.
- **Plano:** listener `visibilitychange` que re-adquire o lock web quando `document.visibilityState==='visible'` e `isScreenActive` (só path web; Capacitor mantém via KeepAwake).

### R22-Q2 🟢 — `SettingsPage` deref antes do guard (código morto)
- **Fato:** [`SettingsPage.tsx:29`](frontend/src/pages/SettingsPage.tsx#L29) lê `currentUser.role` antes do `if (!currentUser) return null` em [`:119`](frontend/src/pages/SettingsPage.tsx#L119). **Seguro hoje** porque `App.tsx:102` já barra `!currentUser` com `<AuthCard/>`, mas o guard tardio é enganoso.
- **Plano:** mover o guard para o topo (ou `currentUser?.role`). Cosmético.

### R22-Q3 — Cobertura de testes da fatia
- **Fato:** nenhuma das páginas/hooks auditados tem teste. As correções F1 (update de macros) e P1 (corrida) são regressões silenciosas sem rede de proteção.
- **Plano:** teste de `handleFormSubmit`→`update` para F1; teste de cancelamento p/ P1 (ou pelo menos render/comportamento).

## Ordem recomendada
🟠 **F1** → 🟡 **Q1, P1, S1** → 🟢 **F2, F3, P2, P3, S2, Q2** + **Q3** (testes junto com F1/P1).
