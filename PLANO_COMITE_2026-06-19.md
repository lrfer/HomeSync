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

## 🟠 Fase G — Arquitetura Backend (C#)

### Passo G1: Tirar regra de negócio do `AuthController.Register`
- [ ] Mover a decisão de `Role` (via `SuperAdminEmails`) e o preenchimento de `AllowedTabs` de [`AuthController.cs:143-158`](backend/Controllers/AuthController.cs#L143-L158) para dentro do `CreateUserCommand`/uma factory de domínio (`User.CreateForRegistration(...)`)
- [ ] Controller passa a só orquestrar (validação de e-mail/família + despacho do comando)
- **Como validar:** testes de `Register` (e-mail duplicado, família inválida, superadmin) movidos/replicados para o handler.

### Passo G2: `LoginBasic` despacha comandos, não actions
- [ ] Reescrever [`AuthController.cs:177-193`](backend/Controllers/AuthController.cs#L177-L193) para chamar `_mediator` diretamente em vez de invocar `Login(...)`/`Register(...)`

### Passo G3: Unificar cálculo de disponibilidade de receitas (DRY)
- [ ] Extrair o cálculo de `matched`/`MatchPercentage`/`UrgencyScore` para um único serviço de domínio (`RecipeAvailabilityCalculator`), consumido tanto pelo handler ([`RecipeQueries.cs:202-219`](backend/Features/Recipes/RecipeQueries.cs#L202-L219)) quanto pelo controller ([`RecipesController.cs:157-167`](backend/Controllers/RecipesController.cs#L157-L167))
- [ ] Eliminar o duplo loop O(receitas×ingredientes)
- **Como validar:** estender testes para cobrir o `MatchPercentage` (hoje só o filtro do handler é testado).

### Passo G4: Consistência de constantes e usings
- [ ] Usar `AllowedTabs.*` no seed ([`Program.cs:149`](backend/Program.cs#L149)) em vez de strings cruas
- [ ] Adicionar `using` para encurtar nomes totalmente qualificados em [`DependencyInjectionExtensions.cs`](backend/Architecture/DependencyInjectionExtensions.cs)

---

## 🟡 Fase F — Frontend (React, 2 apps)

### Passo F1: Quebrar a god-function `request()`
- [ ] Decompor [`core.ts:60-234`](frontend/src/services/api/core.ts#L60-L234) em unidades testáveis: `buildHeaders`, `handleAuthRefresh`, `syncPermissionsFromHeaders`, `mapErrorResponse`, `cacheGetResult`
- [ ] Extrair a sincronização de permissões (escrita em `localStorage` + `window` events) para um interceptor dedicado — tirar do transporte
- **Como validar:** testes unitários por unidade (parte da Iteração 11 — Jest).

### Passo F2: Pacote de auth compartilhado entre os 2 frontends
- [ ] Extrair o single-flight refresh duplicado em [`core.ts:39-58`](frontend/src/services/api/core.ts#L39-L58) e [`authFetch.ts`](system-admin/src/services/authFetch.ts) para um módulo comum parametrizado pelas chaves de `localStorage`

### Passo F3: Performance da `ShoppingListPage`
- [ ] `useMemo` para `activeListItems`/`pendingItems`/`filteredItems`/`groupedPurchases` ([`ShoppingListPage.tsx:128-141`](frontend/src/pages/ShoppingListPage.tsx#L128-L141))
- [ ] Substituir o listener de scroll com `setState` por solução CSS/`ref` ([`ShoppingListPage.tsx:46-64`](frontend/src/pages/ShoppingListPage.tsx#L46-L64)) — remove o acoplamento a `.main-content`
- [ ] Update otimista no toggle do checkbox em vez de reload completo ([`ShoppingListPage.tsx:98-108`](frontend/src/pages/ShoppingListPage.tsx#L98-L108))
- [ ] Confirmar `lazy()` do `recharts` isolado no Dashboard

---

## 🗄️ Fase D — Banco & Operação

### Passo D1: Garantir índice único em `User.Email`
- [ ] Confirmar/criar índice único (case-insensitive) em `User.Email` via migração; assegurar gravação sempre em lower-case

### Passo D2: Migração explícita no deploy de produção
- [ ] Adicionar passo de `dotnet ef database update` (ou `MigrateAsync` controlado por flag) no pipeline, removendo a dependência do `INSERT` manual documentado em [`Program.cs:117-119`](backend/Program.cs#L117-L119)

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

## 📌 Ordem de execução recomendada

`S1 → S2 → G1 → G3 → F3 → F1 → D1 → (demais)` — segurança e DRY de alto impacto primeiro; refatorações de frontend ancoradas na chegada da suíte Jest (Iteração 11).
