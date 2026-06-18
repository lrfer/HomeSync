# 🔍 Auditoria de Código — HomeSync Frontend

> **Validado em 2026-06-17.** Itens marcados com ✅ já foram corrigidos. Itens com ⚠️ estão parcialmente corrigidos. Veja `PLANO_CODE_SMELLS.md` para o plano de ação com os itens pendentes.

Análise de **code smells**, **erros de segurança** e **violações de padrão arquitetural** no frontend principal (`frontend/`) e painel admin (`system-admin/`).

---

## 🔴 Problemas de Segurança

### ✅ SEC-1 · Header `X-User-Id` enviado redundantemente pelo frontend *(CORRIGIDO)*
**Severidade:** 🔴 Alta  
**Arquivo:** [api.ts](file:///a:/HomeSync/frontend/src/services/api.ts#L219-L229)

O frontend lê `currentUser` do `localStorage` e envia manualmente o header `X-User-Id` em **todas** as requisições. Isso é redundante com o JWT e potencialmente perigoso: o `X-User-Id` é o mecanismo de fallback do `IUserContext` em dev. Se esse header for aceito em produção, um atacante pode falsificar identidade enviando qualquer ID.

```typescript
// ⚠️ api.ts:219-229 — enviando userId manualmente do localStorage
try {
  const u = localStorage.getItem('currentUser');
  if (u) {
    const user = JSON.parse(u);
    if (user && user.id) {
      headers['X-User-Id'] = user.id;
    }
  }
} catch (err) { ... }
```

> [!CAUTION]
> **Ação:** Remover o envio do `X-User-Id` do frontend em produção. O backend já extrai o userId do JWT. Validar que o `IUserContext` no backend **não aceita** o header `X-User-Id` quando `ASPNETCORE_ENVIRONMENT != Development`.

---

### ✅ SEC-2 · Token JWT passado como query string no SignalR *(CORRIGIDO)*
**Severidade:** 🔴 Alta  
**Arquivo:** [signalr.ts](file:///a:/HomeSync/frontend/src/services/signalr.ts#L18-L19)

O token JWT é passado como `?access_token=xxx` na URL do WebSocket. Isso expõe o token em logs de servidores web/proxies, browser history e potencialmente em ferramentas de monitoramento.

```typescript
const hubUrlWithToken = token ? `${hubUrl}?access_token=${token}` : hubUrl;
```

> [!WARNING]
> **Ação:** Usar `accessTokenFactory` do SignalR para enviar o token via header, não query string:
> ```typescript
> .withUrl(hubUrl, {
>   accessTokenFactory: () => localStorage.getItem('jwtToken') || '',
>   skipNegotiation: true,
>   transport: HttpTransportType.WebSockets
> })
> ```

---

### SEC-3 · Dados sensíveis do usuário completo no `localStorage`
**Severidade:** 🟡 Média  
**Arquivos:** [App.tsx](file:///a:/HomeSync/frontend/src/App.tsx#L146), [api.ts](file:///a:/HomeSync/frontend/src/services/api.ts#L154-L156) e mais 10 arquivos

O objeto `User` completo (incluindo `role`, `allowedTabs`, `email`, `familyId`) é armazenado como JSON no `localStorage` e lido/parseddo em **10+ locais** diferentes. O `localStorage` é acessível a qualquer script que rode na mesma origin (vulnerável a XSS).

> [!IMPORTANT]
> **Ação:** 
> - Mover dados sensíveis para `sessionStorage` ou um contexto React em memória.  
> - Criar um serviço centralizado `UserStore` que encapsula leitura/escrita, em vez de `JSON.parse(localStorage.getItem('currentUser'))` repetido por toda a codebase.

---

### ✅ SEC-4 · `deleteAccount` não valida a senha de confirmação *(CORRIGIDO)*
**Severidade:** 🟡 Média  
**Arquivo:** [SettingsPage.tsx](file:///a:/HomeSync/frontend/src/pages/SettingsPage.tsx#L68-L92)

O modal de exclusão de conta coleta `deletePasswordConfirm`, mas o valor **nunca é enviado ao backend**. O endpoint `DELETE /auth/delete-account` é chamado sem qualquer confirmação de identidade além do JWT.

```typescript
// SettingsPage.tsx:82 — a senha coletada não é usada
await authApi.deleteAccount(); // ← não envia deletePasswordConfirm!
```

> [!WARNING]
> **Ação:** Enviar `deletePasswordConfirm` ao backend e validar antes de excluir. O endpoint `deleteAccount` no [AuthController.cs](file:///a:/HomeSync/backend/Controllers/AuthController.cs#L775-L793) também não exige confirmação de senha.

---

### ✅ SEC-5 · System-admin sobrescreve `window.fetch` globalmente *(CORRIGIDO)*
**Severidade:** 🟡 Média  
**Arquivo:** [system-admin App.tsx](file:///a:/HomeSync/system-admin/src/App.tsx#L7-L18)

O `window.fetch` global é sobrescrito para injetar o token JWT. Isso pode causar comportamentos inesperados em bibliotecas de terceiros e dificulta debugging.

```typescript
const originalFetch = window.fetch;
window.fetch = async (input, init) => { ... };
```

> [!IMPORTANT]
> **Ação:** Criar uma função `authFetch()` wrapper em vez de monkeypatching o `window.fetch`.

---

## 🟠 Code Smells Arquiteturais

### ✅ ARCH-1 · "God Component" — System-admin App.tsx com 2332 linhas *(CORRIGIDO)*
**Severidade:** 🔴 Crítica  
**Arquivo:** [system-admin App.tsx](file:///a:/HomeSync/system-admin/src/App.tsx) — **2332 linhas, 113KB**

Um único componente contém **toda a aplicação**: login, dashboard, gerenciamento de usuários, famílias, logs, database manager, GitHub issues, bug reports, comentários. Sem componentes filhos, sem separação de concerns.

> [!CAUTION]
> **Ação:** Refatorar em:
> - `pages/` — `LoginPage`, `DashboardPage`, `UsersPage`, `FamiliesPage`, `LogsPage`, `DatabasePage`, `IssuesPage`
> - `services/api.ts` — Centralizar chamadas API
> - `components/` — Modais, tabelas, forms reutilizáveis
> - `context/AuthContext.tsx` — Estado de autenticação

---

### ARCH-2 · God Component — ShoppingListPage com 1431 linhas
**Severidade:** 🟠 Alta  
**Arquivo:** [ShoppingListPage.tsx](file:///a:/HomeSync/frontend/src/pages/ShoppingListPage.tsx) — **1431 linhas, 64KB**

Contém: checklist, histórico de compras, controle de gastos, scanner NFC-e/OCR, importação de meal plan, edição inline, co-shopping presence, múltiplas listas. Deveria ser decomposto.

> [!IMPORTANT]
> **Ação:** Extrair para sub-componentes: `ShoppingChecklist`, `PurchaseHistory`, `ExpensesReport`, `NfceScanner`, `CoShoppersBadge`.

---

### ARCH-3 · God Component — DietPage com 1018 linhas  
**Severidade:** 🟠 Alta  
**Arquivo:** [DietPage.tsx](file:///a:/HomeSync/frontend/src/pages/DietPage.tsx) — **1018 linhas, 48KB**

Combina diário de dieta e planejamento semanal em um único componente com ~30 estados. Cálculos de macros duplicados em vários métodos.

---

### ARCH-4 · God Component — SettingsPage com 859 linhas
**Severidade:** 🟡 Média  
**Arquivo:** [SettingsPage.tsx](file:///a:/HomeSync/frontend/src/pages/SettingsPage.tsx) — **859 linhas, 42KB**

Contém drawers para família, membros, senha, LGPD, painel SystemAdmin, e vários modais.

---

### ✅ ARCH-5 · Sem AuthContext — estado de autenticação gerenciado via props e localStorage *(CORRIGIDO)*
**Severidade:** 🟠 Alta  
**Arquivos:** [App.tsx](file:///a:/HomeSync/frontend/src/App.tsx#L140-L175)

Todo o estado de autenticação (`currentUser`, `activeProfile`, `loginEmail`, etc.) vive no `AppContent` e é passado via prop-drilling para todos os componentes filhos. Não existe um `AuthContext`.

```typescript
// App.tsx:637-644 — prop drilling massivo
<SettingsPage 
  activeProfile={activeProfile} 
  setActiveProfile={setActiveProfile} 
  currentUser={currentUser} 
  setCurrentUser={setCurrentUser} 
  handleLogout={handleLogout} 
/>
```

> [!IMPORTANT]
> **Ação:** Criar `AuthContext` com `useAuth()` hook para centralizar `currentUser`, `login()`, `logout()`, `activeProfile`.

---

### ⚠️ ARCH-6 · Import fora do topo do arquivo *(PARCIALMENTE CORRIGIDO)*
**Severidade:** 🟡 Baixa  
**Arquivo:** [App.tsx](file:///a:/HomeSync/frontend/src/App.tsx#L105)

```typescript
// Linha 105 — import no meio do arquivo, depois do componente BackButtonHandler
import { SnackbarProvider, useSnackbar } from './context/SnackbarContext';
```

---

### ARCH-7 · Arquivo `types/requests.ts` não é utilizado pela camada API
**Severidade:** 🟡 Baixa  
**Arquivo:** [requests.ts](file:///a:/HomeSync/frontend/src/types/requests.ts)

Os DTOs `LoginRequest`, `RegisterRequest`, etc. estão definidos mas **nunca são importados** por `api.ts`. As chamadas API usam objetos inline.

---

## 🟡 Code Smells Gerais

### ⚠️ SMELL-1 · Lógica de snackbar type-detection via `includes()` em strings *(PARCIALMENTE CORRIGIDO — centralizado em `showMessage.ts` mas heurística mantida)*
**Severidade:** 🟡 Média  
**Arquivos:** [ShoppingListPage.tsx](file:///a:/HomeSync/frontend/src/pages/ShoppingListPage.tsx#L15-L23), [DietPage.tsx](file:///a:/HomeSync/frontend/src/pages/DietPage.tsx#L23-L31)

Pattern duplicado em múltiplas pages — uma função `alert()` local que tenta adivinhar o tipo de snackbar (success/error/info) baseada em palavras-chave na mensagem.

```typescript
const alert = (msg: string) => {
  if (msg.toLowerCase().includes('erro') || msg.toLowerCase().includes('falha') || msg.toLowerCase().includes('não')) {
    showSnackbar(msg, 'error');
  } else if (msg.toLowerCase().includes('sucesso') || ...) {
    showSnackbar(msg, 'success');
  } else {
    showSnackbar(msg, 'info');
  }
};
```

> [!WARNING]
> **Ação:** Remover a heurística. Chamar `showSnackbar(msg, 'success')` ou `showSnackbar(msg, 'error')` diretamente em cada call site — o chamador já sabe se é sucesso ou erro.

---

### SMELL-2 · OCR de tabela nutricional é FAKE (hardcoded)
**Severidade:** 🟡 Média  
**Arquivo:** [DietPage.tsx](file:///a:/HomeSync/frontend/src/pages/DietPage.tsx#L466-L482)

A funcionalidade de "Escanear Tabela Nutricional (OCR)" na DietPage é um **mock**: espera 1.5s e retorna dados fixos.

```typescript
async function handleOcrUpload(e: React.ChangeEvent<HTMLInputElement>) {
  setOcrLoading(true);
  setTimeout(() => {
    setCalories('350'); setCarbs('45'); setProteins('25'); setFats('8');
    setName('Produto Escaneado');
    setOcrLoading(false);
  }, 1500);
}
```

> [!WARNING]
> **Ação:** Implementar OCR real (Gemini) ou remover o botão/funcionalidade para evitar confusão do usuário.

---

### ⚠️ SMELL-3 · Uso massivo de `(window as any).Capacitor` (~20 ocorrências) *(PARCIALMENTE CORRIGIDO — `platform.ts` criado, mas `pantryNotifications.ts` e `SettingsPage.tsx` ainda usam diretamente)*
**Severidade:** 🟡 Média  
**Arquivos:** 7 arquivos distintos

A verificação `(window as any).Capacitor` é repetida em ~20 locais. Sem tipagem, sem abstração.

> [!IMPORTANT]
> **Ação:** Criar `src/utils/platform.ts`:
> ```typescript
> export const isNative = () => !!(window as any).Capacitor?.getPlatform?.() !== 'web';
> export const isCapacitor = () => !!(window as any).Capacitor;
> ```

---

### SMELL-4 · Uso de `any` em excesso
**Severidade:** 🟡 Média  
**Arquivos:** Todos os 13 arquivos `.ts`/`.tsx` do frontend

`as any` aparece em todos os 13 arquivos fonte. Destaques:
- `offlineSync.ts` — getLocal* retorna `any[]` em vez dos tipos corretos
- `api.ts` — `profilesApi` retorna `Promise<any>`, `Promise<any[]>` 
- `ShoppingListPage.tsx` — `nfceItems` tipado como `any[]`
- `DietPage.tsx` — `(weeklyPlan as any)?.entries` — cast frequente porque o tipo `MealPlan` tem campos `any`

---

### ✅ SMELL-5 · `window.confirm()` usado em app Capacitor (6 ocorrências) *(CORRIGIDO — `ConfirmDialog.tsx` criado, 0 ocorrências restantes)*
**Severidade:** 🟡 Média  
**Arquivos:** [ShoppingListPage.tsx](file:///a:/HomeSync/frontend/src/pages/ShoppingListPage.tsx#L490), [PantryPage.tsx](file:///a:/HomeSync/frontend/src/pages/PantryPage.tsx#L198), [DietPage.tsx](file:///a:/HomeSync/frontend/src/pages/DietPage.tsx#L387), [SettingsPage.tsx](file:///a:/HomeSync/frontend/src/pages/SettingsPage.tsx#L250)

`window.confirm()` bloqueia a thread e tem aparência nativa do browser (não combina com o design do app). No Capacitor/Android, a experiência é péssima.

> [!IMPORTANT]
> **Ação:** Substituir por um modal de confirmação customizado (componente `ConfirmDialog`), consistente com o design do app.

---

### SMELL-6 · CSS inline excessivo em componentes JSX
**Severidade:** 🟡 Média  
**Arquivos:** Todos os arquivos de page/componente

Praticamente todo o layout e estilo dos componentes é feito com `style={{...}}` inline (ex: [App.tsx login form](file:///a:/HomeSync/frontend/src/App.tsx#L377-L554)). Isso impossibilita reuso, theming e manutenção.

---

### SMELL-7 · CSS-in-JSX com `<style>` tags dentro de componentes
**Severidade:** 🟡 Baixa  
**Arquivos:** [SettingsPage.tsx](file:///a:/HomeSync/frontend/src/pages/SettingsPage.tsx#L262-L365), [Layout.tsx](file:///a:/HomeSync/frontend/src/components/Layout.tsx#L106-L112)

Blocos `<style>{...}</style>` renderizados dentro do JSX em cada render. Cada vez que o componente re-renderiza, o CSS é re-injetado no DOM.

> [!TIP]
> **Ação:** Mover os estilos para `index.css` ou criar arquivos CSS módulo por componente.

---

### ✅ SMELL-8 · `localStorage.getItem('currentUser')` parseado repetidamente *(CORRIGIDO — centralizado no `AuthContext`)*  
**Severidade:** 🟡 Média  
**Arquivos:** 10+ arquivos

O pattern `JSON.parse(localStorage.getItem('currentUser'))` aparece em:
- `api.ts` (3x), `App.tsx` (3x), `ShoppingListPage.tsx` (1x), `logger.ts` (2x), `Layout.tsx`, `CookingMode.tsx`

Sem validação de schema, sem cache, sem centralização.

---

### ✅ SMELL-9 · Evento `window.dispatchEvent` usado como pub/sub entre componentes *(CORRIGIDO — reduzido de 8+ para 1 ocorrência apenas em `signalr.ts`)*
**Severidade:** 🟡 Média  
**Arquivos:** Múltiplos

O frontend usa 8+ custom events no `window` como sistema de comunicação entre componentes:
- `pantry-sync-updated`, `recipes-sync-updated`, `shopping-sync-updated`
- `user-permissions-changed`, `unauthorized-logout`
- `offline-queue-changed`, `theme-changed`
- `signalr-user-presence`

Isso dificulta rastreamento de fluxo de dados e debugging.

> [!TIP]
> **Ação:** Migrar para React Context ou um event bus tipado.

---

### ✅ SMELL-10 · Cálculo de macros duplicado em 3 locais na DietPage *(CORRIGIDO — `macroCalculator.ts` criado)*
**Severidade:** 🟡 Baixa  
**Arquivo:** [DietPage.tsx](file:///a:/HomeSync/frontend/src/pages/DietPage.tsx#L190-L205), [L285-L295](file:///a:/HomeSync/frontend/src/pages/DietPage.tsx#L285-L295), [L499-L519](file:///a:/HomeSync/frontend/src/pages/DietPage.tsx#L499-L519)

O cálculo de macros por receita está copy-pastado em 3 locais diferentes com variações sutis (`protein` vs `proteins`, `fat` vs `fats`). Um bug nesse cálculo precisaria ser corrigido em 3 lugares.

> [!IMPORTANT]
> **Ação:** Extrair para `utils/macroCalculator.ts` com tipagem forte.

---

### SMELL-11 · Campos de compatibilidade poluem os tipos
**Severidade:** 🟡 Baixa  
**Arquivo:** [responses.ts](file:///a:/HomeSync/frontend/src/types/responses.ts)

Múltiplos DTOs têm seções `// Compatibility fields` com campos duplicados (`protein` vs `proteins`, `fat` vs `fats`, `macros` vs `macrosPer100` vs `macronutrients`). Isso gera confusão e facilita bugs (vide SMELL-10).

---

### ✅ SMELL-12 · `API_BASE` hardcoded em system-admin *(CORRIGIDO — usa `import.meta.env.VITE_API_BASE_URL`)*
**Severidade:** 🟡 Média  
**Arquivo:** [system-admin App.tsx](file:///a:/HomeSync/system-admin/src/App.tsx#L4)

```typescript
const API_BASE = 'http://localhost:5000/api/v1';
```

Hardcoded para `localhost:5000`. Não usa variável de ambiente.

---

---

## 🆕 Novos Smells Identificados na Validação (2026-06-17)

### NEW-1 · `console.log/error/warn` ignorando o `logger.ts` existente
**Severidade:** 🟡 Média  
**Arquivos:** 17 arquivos, 56 ocorrências

O serviço `logger.ts` existe e é usado corretamente em `api.ts`, mas 16 outros arquivos ainda usam `console.error/log/warn` diretamente. Em produção/Capacitor esses logs não são capturados.

> **Ação:** Substituir `console.error` em pontos de erro de API pelo `logApiError` do `logger.ts`. `console.log` de debug deve ser simplesmente removido.

---

### NEW-2 · Imports estáticos fora de ordem em `App.tsx` (resíduo do ARCH-6)
**Severidade:** 🟡 Baixa  
**Arquivo:** `frontend/src/App.tsx:19-24`

As linhas 19–24 têm imports estáticos (`offlineSync`, `signalr`, `@capacitor/app`, `@capacitor/local-notifications`, `api`, `pantryNotifications`) posicionados **depois** das declarações `lazy()`, que por convenção são imports. Viola a regra `import/first` e confunde a leitura do arquivo.

> **Ação:** Mover os imports das linhas 19–24 para o bloco de imports estáticos no topo do arquivo, antes das declarações `lazy`.

---

### NEW-3 · Backend: null checks redundantes em `AuthController`
**Severidade:** 🟡 Baixa  
**Arquivo:** `backend/Controllers/AuthController.cs`

O padrão `var userId = _userContext.UserId; if (userId == null) throw BadRequestException(...)` aparece 14+ vezes em endpoints decorados com `[Authorize]`. Como o middleware JWT garante que o claim existe em endpoints autenticados, esses checks são redundantes e geram boilerplate.

> **Ação:** Criar método helper `GetRequiredUserId()` no `AuthController` (ou base controller) que encapsula o check e throw, substituindo os 14+ locais.

---

## 📊 Resumo por Severidade

| Severidade | Qtd | Itens |
|---|---|---|
| 🔴 Crítica/Alta | 5 | SEC-1, SEC-2, ARCH-1, ARCH-2, ARCH-5 |
| 🟠 Alta | 3 | ARCH-3, SEC-3, SMELL-3 |
| 🟡 Média | 11 | SEC-4, SEC-5, ARCH-4, SMELL-1, SMELL-2, SMELL-4, SMELL-5, SMELL-6, SMELL-8, SMELL-9, SMELL-12 |
| 🟡 Baixa | 4 | ARCH-6, ARCH-7, SMELL-7, SMELL-10, SMELL-11 |

---

## 🎯 Prioridades Recomendadas

### Fase 1 — Segurança (prioridade máxima)
1. **SEC-1** — Remover `X-User-Id` header do frontend
2. **SEC-2** — Usar `accessTokenFactory` no SignalR
3. **SEC-4** — Enviar confirmação de senha na exclusão de conta

### Fase 2 — Arquitetura (alto impacto)
4. **ARCH-5** — Criar `AuthContext` + `useAuth()` hook
5. **SMELL-3** — Criar `utils/platform.ts` para Capacitor checks
6. **SMELL-8** — Criar `UserStore` centralizado
7. **SMELL-1** — Remover heurística de alert e chamar snackbar tipado

### Fase 3 — Refatoração de componentes
8. **ARCH-1** — Decompor system-admin App.tsx
9. **ARCH-2** — Decompor ShoppingListPage em sub-componentes
10. **ARCH-3** — Decompor DietPage
11. **SMELL-10** — Extrair cálculo de macros para util

### Fase 4 — Limpeza
12. **SMELL-2** — Implementar ou remover OCR fake
13. **SMELL-5** — Substituir `window.confirm` por modal customizado
14. **SMELL-6/7** — Mover CSS inline para arquivos CSS
15. **ARCH-7/SMELL-11** — Limpar tipos de compatibilidade não usados
16. **SMELL-12** — Usar env var no system-admin
