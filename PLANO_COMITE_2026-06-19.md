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

- [ ] Testes Jest para as unidades extraídas de `request()` (F1) cobrindo: offline, refresh 401, re-fetch 403, fallback 502, detecção de HTML/ngrok
- [ ] Teste da condição de corrida no toggle (reload sem `await` — [`ShoppingListPage.tsx:104`](frontend/src/pages/ShoppingListPage.tsx#L104))
- [ ] Tratar 401 aninhado dentro do re-fetch de permissões pós-403 ([`core.ts:159-178`](frontend/src/services/api/core.ts#L159-L178))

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

## 🔴 R2-Q0 — Projeto de testes do backend não compila (BLOQUEANTE)
- [ ] Atualizar os 3 testes quebrados pelas mudanças de assinatura da Rodada 1:
  - [ ] [`RecipesControllerTests.cs:23`](backend/Tests/Controllers/RecipesControllerTests.cs#L23) — ctor de `RecipesController` agora exige `IRecipeAvailabilityCalculator` (passar mock ou instância real)
  - [ ] [`GetRecipesByAvailableIngredientsQueryHandlerTests.cs:27`](backend/Tests/Features/Recipes/Queries/GetRecipesByAvailableIngredientsQueryHandlerTests.cs#L27) — handler agora exige `IRecipeAvailabilityCalculator calculator`
  - [ ] [`CreateUserCommandHandlerTests.cs:18,26,36,47,57`](backend/Tests/Features/Auth/Commands/CreateUserCommandHandlerTests.cs#L18) — handler agora exige `IConfiguration`; `CreateUserCommand` mudou para `(Email, Name, PasswordHash, FamilyId)` (não recebe mais `User`)
- **Por quê:** `dotnet build Tests/HomeSync.Api.UnitTests.csproj` falha com 7 erros `CS7036`. Enquanto não compilar, **nenhum** teste do backend roda — a suíte de 416 está sem cobertura efetiva. **Corrigir antes de tudo, junto com R2-Q1** (mesmos arquivos/área).
- **Nota:** a injeção de `IConfiguration` em `CreateUserCommandHandler` reintroduziu acoplamento à config no handler — ao ajustar o teste, avaliar se a leitura de `SuperAdminEmails` não deveria virar uma abstração (`ISuperAdminPolicy`) mais testável.

## 🧪 R2-Q1 — Testes do `RecipeAvailabilityCalculator` (prioridade alta)
- [ ] Criar `RecipeAvailabilityCalculatorTests` cobrindo: match exato (`IsExactMatch`), parcial (`IsPartialMatch`), `MatchPercentage` arredondado, match via `Alternatives`, `UrgencyScore` por validade ≤3 dias e receita sem ingredientes (retorna `100%/0`)
- **Por quê:** G3 isolou a lógica numa unidade testável mas não cobriu — hoje só o filtro do handler é testado. Fecha a dívida do plano original.
- **Onde:** `backend/Tests` (suite que já tem 416 testes).

## ⚙️ R2-G1 — Encurtar nomes totalmente qualificados (nit)
- [ ] Adicionar `using HomeSync.Api.Features.Recipes.Services;` em [`RecipesController.cs`](backend/Controllers/RecipesController.cs) e [`RecipeQueries.cs`](backend/Features/Recipes/RecipeQueries.cs); trocar os FQNs do campo/ctor `IRecipeAvailabilityCalculator`
- **Por quê:** consistência (G4 pediu); legibilidade.

## 🟡 R2-F1 — Toggle otimista sem reload redundante (perf)
- [ ] No `handleToggle` da [`ShoppingListPage.tsx`](frontend/src/pages/ShoppingListPage.tsx#L78-L90), remover/condicionar o `loadShoppingList()` no caminho de sucesso — o `setItems` otimista já reflete o estado; o reload anula o ganho de fluidez e refaz o round-trip
- **Por quê:** o objetivo do F3 era responsividade; reload no sucesso é contraditório. Manter o reload só no rollback/erro ou via SignalR.

## 🗄️ R2-D1 — Unicidade de e-mail case-insensitive no banco (hardening, opcional)
- [ ] Garantir unicidade independente de caixa: índice em `lower(Email)` (Postgres `CREATE UNIQUE INDEX ... ON "Users" (lower("Email"))`) ou coluna `citext`, via migração
- **Por quê:** hoje a unicidade depende de o app sempre gravar lower-case; um caminho legado/seed que escape disso permitiria duplicata. Defesa em profundidade.

## 🗄️ R2-D2 — `MigrateAsync` no startup vs. múltiplas réplicas (operacional)
- [ ] Ao escalar para >1 instância, mover a migração para um *init job*/etapa de pipeline dedicada (ou lock distribuído), em vez de cada réplica chamar `MigrateAsync()` no boot
- **Por quê:** corrida de migração concorrente. Para 1 instância atual está ok — registrar como condição de escala.

## 🛡️ R2-S1 — User enumeration no `LoginBasic` (informativo, baixa prioridade)
- [ ] Avaliar se o fluxo "login-ou-cadastro num passo" deve uniformizar respostas (e-mail existente+Name → erro de senha vs. e-mail novo → cria conta são observáveis distintos)
- **Por quê:** inerente ao recurso, não regressão. Só decidir conscientemente o trade-off UX × privacidade.

## 🧪 R2-Q2 — Config do Jest (entrelaçada com Iteração 11)
- [ ] Resolver os erros de type-check **pré-existentes** em arquivos de teste: `global` em `logger.test.ts` (faltam `@types/node`/`types: ["node"]`) e `toBeInTheDocument` em `DietDiary.test.tsx` (falta `@testing-library/jest-dom` no setup)
- **Por quê:** não vêm deste refactor, mas mascaram o `tsc` do frontend. Parte da [[test-automation-status]] (Iteração 11 = Jest frontend).

---

## 📌 Ordem de execução recomendada (Rodada 2)

`R2-Q0 (bloqueante) → R2-Q1 → R2-G1 → R2-F1 → R2-D1 → R2-Q2 → (R2-D2/R2-S1 quando relevante)` — desbloquear a compilação dos testes primeiro, depois fechar a dívida de cobertura e os nits de baixo custo; R2-D2/R2-S1 são condicionais (escala / decisão de produto).

### Mapa dos resíduos da Rodada 1 → Rodada 2

| Origem (Rodada 1) | Item Rodada 2 | Tipo |
|---|---|---|
| G1 (`CreateUserCommand`/handler assinatura) | **R2-Q0** | 🔴 Bloqueante (testes não compilam) |
| G3 (`RecipeAvailabilityCalculator` sem testes) | **R2-Q1** + **R2-Q0** | 🧪 Cobertura |
| G4 (FQN não encurtados) | **R2-G1** | ⚙️ Nit |
| F3 (reload redundante no toggle) | **R2-F1** | 🟡 Perf |
| D1 (índice case-sensitive) | **R2-D1** | 🗄️ Hardening |
| D2 (`MigrateAsync` em réplicas) | **R2-D2** | 🗄️ Operacional |
