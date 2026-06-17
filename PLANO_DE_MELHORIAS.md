# HomeSync — Plano de Melhorias

> Documento gerado em 2026-06-17. Cole este arquivo numa nova sessão com Claude para retomar o trabalho com contexto completo.

---

## Contexto do Projeto

**HomeSync** é um app de gerenciamento doméstico com:
- **Frontend mobile/web:** React + Vite + Capacitor (Android) em `frontend/`
- **Frontend admin:** React + Vite em `system-admin/` (não vai no APK)
- **Backend:** ASP.NET Core 8 + PostgreSQL + EF Core em `backend/`

**Módulos:** Dispensa, Lista de Compras, Receitas, Dieta (diário + plano semanal), Família (grupos com convite), System-Admin (logs + GitHub issues).

**Arquitetura:** CQRS caseiro (`MediatorBus`), `IRepository<T>` genérico, `IUserContext` com claims JWT, `PermissionMiddleware` por `AllowedTabs`, SignalR para sync em tempo real, Gemini para OCR e geração de plano IA.

---

## ✅ FASE 1 — Concluída (2026-06-17)

### 1.1 Segredos comprometidos no repositório

| Arquivo | Status | Descrição |
|---|---|---|
| `.gitignore` | ✅ | `backend/appsettings.json` adicionado ao ignore |
| `backend/appsettings.json` | ✅ | Todos os segredos zerados (token GitHub, JWT secret, senha admin) |
| `backend/appsettings.example.json` | ✅ | Criado com placeholders documentados |

> ⚠️ **Ação manual pendente:** Revogar o PAT GitHub `ghp_yGrcnfpZ...` em Settings → Developer settings → Tokens. Rotacionar a senha do admin e o JWT secret em produção. O `appsettings.json` ainda está no histórico git — considerar `git filter-repo` para expurgar.

### 1.2 IDOR / Broken Access Control

| Arquivo | Status | Descrição |
|---|---|---|
| `backend/Models/UserProfile.cs` | ✅ | Adicionado `OwnerId` (FamilyId ?? UserId do criador) |
| `backend/Program.cs` | ✅ | `ALTER TABLE UserProfiles ADD COLUMN OwnerId` no startup |
| `backend/DTOs/Requests/CreateFamilyRequest.cs` | ✅ | Removido `CreatorUserId` do body — vem do JWT |
| `backend/DTOs/Requests/JoinFamilyRequest.cs` | ✅ | Removido `UserId` do body — vem do JWT |
| `backend/Controllers/AuthController.cs` | ✅ | `CreateFamily`/`JoinFamily` usam `_userContext.UserId`; `GET /user/{id}`, `/family/{id}`, `/family-members/{id}` validam pertencimento |
| `backend/Features/Auth/AuthCommands.cs` | ✅ | `CreateProfileCommandHandler` seta `OwnerId = FamilyId ?? UserId` |
| `backend/Features/Auth/AuthQueries.cs` | ✅ | `GetAllProfilesQuery` filtra por `OwnerId` (legados com null ainda passam) |
| `backend/Middleware/PermissionMiddleware.cs` | ✅ | Valida `X-Active-Profile-Id` contra `OwnerId` do perfil no banco |
| `backend/Features/Pantry/PantryQueries.cs` | ✅ | `GetPantryItemById` verifica `ProfileId == ActiveProfileId` |
| `backend/Features/Recipes/RecipeQueries.cs` | ✅ | `GetRecipeById` verifica `ProfileId == ActiveProfileId` |
| `backend/Features/Shopping/ShoppingQueries.cs` | ✅ | `GetShoppingItemById` verifica `ProfileId == ActiveProfileId` |
| `frontend/src/services/api.ts` | ✅ | `createFamily(name)` e `joinFamily(code)` sem userId no body |
| `frontend/src/pages/SettingsPage.tsx` | ✅ | Chamadas atualizadas |

---

## 🔴 FASE 2 — Segurança Complementar (Próxima)

### 2.1 Fortalecer JWT
**Arquivos:** `backend/Program.cs`, `backend/Services/Implementations/TokenService.cs`
- `ValidateIssuer = true` + `ValidAudience = "homesync-app"` + `ValidIssuer = "homesync-api"`
- Trocar `Encoding.ASCII` por `Encoding.UTF8`
- Expiração de 1h + refresh token (tabela `RefreshTokens`)
- Com refresh token, revogação ao deletar conta funciona imediatamente

### 2.2 Aumentar custo do PBKDF2
**Arquivo:** `backend/Helpers/PasswordHasher.cs`
- `Iterations` de `10_000` → `600_000` (OWASP 2024 para PBKDF2-SHA256)
- Retrocompatível — o formato `{iterations}.{salt}.{hash}` já versiona

### 2.3 Refatorar PermissionMiddleware para usar políticas
**Arquivo:** `backend/Middleware/PermissionMiddleware.cs`
- Substituir `path.Contains("/recipes")` por políticas de autorização do ASP.NET (`[Authorize(Policy = "RequiresRecipes")]`)
- Corrige false positives de rotas com substring em comum

### 2.4 Sanitizar PII antes de enviar ao GitHub
**Arquivo:** `backend/Features/SystemLogs/SystemLogsCommands.cs` (`ReportBugCommandHandler`)
- Antes de montar a issue: redigir e-mail parcialmente (`l****@hotmail.com`), truncar `UserId` (8 chars), omitir device details com PII
- Adicionar aviso de repositório privado no corpo da issue

### 2.5 API Key do Gemini fora da URL
**Arquivo:** `backend/Services/Implementations/GeminiService.cs`
- Mover de `?key={apiKey}` para header `x-goog-api-key`
- Remover hack de prefixo `"AIzaSy" + apiKey` — validar a chave explicitamente

### 2.6 Rate limit no `/logs/client`
**Arquivo:** `backend/Program.cs` + `backend/Controllers/LogsController.cs`
- Nova `RateLimiterPolicy` "LogsClientPolicy" (ex.: 20 req/min por IP)
- `[EnableRateLimiting("LogsClientPolicy")]` em `LogClientError`

### 2.7 Validação de força de senha no registro
**Arquivo:** criar `backend/Validators/RegisterRequestValidator.cs`
- FluentValidation: mín. 8 chars, ≥1 maiúscula, ≥1 número, ≥1 símbolo

---

## 🟡 FASE 3 — Qualidade / Bad Smells (Refatoração)

### 3.1 Migrar schema para EF Core Migrations
**Arquivo:** `backend/Program.cs` (linhas 211-283)
- Remover `EnsureCreated()` + `ExecuteSqlRaw` manuais de startup
- `dotnet ef migrations add InitialCreate`
- Substituir loop de retry por health check

### 3.2 Remover parâmetros mortos do LogsController
**Arquivo:** `backend/Controllers/LogsController.cs`
- Remover `[FromQuery] string requestingUserId` de todos os endpoints (não é usado — auth real é via `User.IsInRole`)

### 3.3 Unificar registro de handlers no DI
**Arquivo:** `backend/Program.cs` (linhas 40-48)
- Remover registros manuais redundantes — o auto-registro por reflection (linhas 50-78) já os cobre

### 3.4 Substituir Console.WriteLine por ILogger
**Arquivo:** `backend/Program.cs`
- Usar `app.Logger` para os ~8 `Console.WriteLine` do bloco de startup

### 3.5 Refatorar `request()` no frontend
**Arquivo:** `frontend/src/services/api.ts`
- Extrair helper `logApiError(...)` — elimina 3 blocos de ~15 linhas duplicadas de `sendLog`
- Remover URL ngrok hardcoded (linhas 16/21) — usar só `VITE_API_BASE_URL` com fallback `/api/v1`
- Corrigir bloco 403 (linha 306): faz fetch sem `Authorization` header → sempre retorna 401

### 3.6 Corrigir LoginBasic
**Arquivo:** `backend/Controllers/AuthController.cs` (linha 170-185)
- Substituir detecção de `ConflictObjectResult` por reflection por uma query direta

### 3.7 Limpar resíduos da migração Mongo→Postgres
- Renomear comentários que citam "MongoDB"/"coleções"
- Endpoints `db-collections` e `db-collections/{name}` em LogsController — adaptar para tabelas Postgres ou remover
- Renomear `IDocument` para `IEntity`

### 3.8 Renomear parâmetro feio
**Arquivo:** `backend/Controllers/AuthController.cs:34`
- `env_param` → `env`

---

## 🟢 FASE 4 — Melhorias de Funcionalidade

### 4.1 Recuperação de senha real
- `ForgotPassword` é stub — implementar token de reset por e-mail (SendGrid / Resend / SMTP)
- Tabela `PasswordResetTokens` (token hash, userId, expiration, used)
- Novo endpoint `POST /auth/reset-password`

### 4.2 2FA para SystemAdmin
- TOTP via `OtpNet` (Google Authenticator / Authy)
- Campo `TwoFactorSecret` em `User`, configurado via settings
- Login de SystemAdmin exige código TOTP após senha

### 4.3 Push notifications de validade da despensa
- `TimerService`/`TimerPlugin` Android já existe — conectar ao `GET /pantry/expiring?days=3`
- Web: Service Worker com `Notification API`

### 4.4 Lista de compras inteligente
- `PurchaseHistory` já modelado — usar para sugerir recompra, estimar preço, ordenar por corredor
- Endpoint `GET /shopping/smart-suggestions?familyId=...`

### 4.5 Lookup de nutrição por código de barras (Open Food Facts)
- `GET /pantry/lookup-nutrition?barcode=...` → Open Food Facts API gratuita
- Cachear em `GlobalProduct`; fallback para Gemini OCR

### 4.6 Relatórios de gastos com visualização
- Frontend: gráfico de barras mês a mês no Dashboard (recharts ou chart.js)
- Backend: `GET /shopping/expenses/monthly?months=6`

### 4.7 Ranking "o que cozinhar com o que tenho"
- Evoluir `GET /recipes/available` para retornar `matchPercentage` e `urgencyScore` (ingredientes próximos do vencimento sobem no ranking)
- Frontend: aba "Sugestões" na página de receitas

---

## Guia para nova sessão com Claude

Cole este bloco no início da conversa:

```
Projeto: HomeSync (gerenciamento doméstico)
Stack: ASP.NET Core 8 + PostgreSQL + EF Core (backend), React + Vite + Capacitor (frontend mobile/web), React + Vite (system-admin)
Arquitetura: CQRS caseiro (MediatorBus), IRepository<T>, IUserContext com JWT claims, PermissionMiddleware

Fase 1 do plano de melhorias já foi implementada (segredos removidos do appsettings.json, IDOR de família/perfil corrigido com OwnerId em UserProfile, endpoints de auth com checks de ownership, middleware validando X-Active-Profile-Id).

Estou continuando pela Fase [2/3/4] do arquivo PLANO_DE_MELHORIAS.md na raiz do projeto.
```
