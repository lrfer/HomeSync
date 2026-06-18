# Plano de Ação — Correção de Code Smells

> Gerado em 2026-06-17. Baseado na auditoria em `analysis_code_smells.md`.  
> **Deletar este arquivo quando todas as fases forem concluídas.**

---

## Status da Auditoria

### ✅ Já corrigidos (não implementar novamente)

| Item | Correção já feita |
|---|---|
| SEC-1 | `X-User-Id` header removido de `api.ts` |
| SEC-2 | SignalR usa `accessTokenFactory` em `signalr.ts` |
| SEC-4 | `deleteAccount` envia senha de confirmação ao backend |
| SEC-5 | `window.fetch` monkeypatch substituído por `authFetch.ts` no system-admin |
| ARCH-1 | `system-admin/App.tsx` decomposto em 7 páginas em `system-admin/src/pages/` |
| ARCH-5 | `AuthContext.tsx` + `useAuth()` criados; prop-drilling eliminado |
| SMELL-3 | `platform.ts` criado com `isCapacitor`, `isNative`, `getPlatform` |
| SMELL-5 | `ConfirmDialog.tsx` criado; `window.confirm` eliminado (0 ocorrências) |
| SMELL-8 | `JSON.parse(localStorage.getItem('currentUser'))` centralizado no `AuthContext` |
| SMELL-9 | `window.dispatchEvent` reduzido de 8+ para 1 ocorrência (apenas `signalr.ts`) |
| SMELL-10 | `macroCalculator.ts` criado; cálculo de macros centralizado |
| SMELL-12 | `API_BASE` usa `import.meta.env.VITE_API_BASE_URL` no system-admin |

---

## Fases do Plano

### Fase A — Fixes rápidos (~2-3h) · Dia 1

Alterações isoladas, baixo risco, sem mudança arquitetural.

#### A-1 · SMELL-3 residual — 2 arquivos ainda não usam `platform.ts`
**Arquivos:** `frontend/src/services/pantryNotifications.ts` e `frontend/src/pages/SettingsPage.tsx:459`

- `pantryNotifications.ts`: remover a função `isNative()` local e substituir pelo import de `platform.ts`
- `SettingsPage.tsx:459`: substituir `!(window as any).Capacitor` por `!isCapacitor()` (importar de `platform.ts`)

#### A-2 · ARCH-6 residual — Imports regulares fora de ordem em `App.tsx`
**Arquivo:** `frontend/src/App.tsx:19-24`

Os imports de `offlineSync`, `signalr`, `@capacitor/app`, `@capacitor/local-notifications`, `api` e `pantryNotifications` estão após as declarações `lazy()` — violação de `import/first`. Mover todos os imports estáticos para o topo do arquivo (antes das declarações `lazy`).

#### A-3 · ARCH-7 — Deletar `types/requests.ts` se não é importado por `api.ts`
**Arquivo:** `frontend/src/types/requests.ts`

Verificar se `requests.ts` é importado em algum lugar fora de `types.ts`. Se não, deletar o arquivo e remover o re-export de `types.ts`.

#### A-4 · NEW-1 — Substituir `console.log/error/warn` pelo `logger.ts`
**Arquivos:** 17 arquivos com 56 ocorrências (maior concentração em `CookingMode.tsx:7`, `ShoppingListPage.tsx:7`, `logger.ts:5`, `indexedDbQueue.ts:6`, `offlineSync.ts:6`)

O serviço `logger.ts` já existe mas não é usado em todos os lugares. Substituir `console.error(...)` por `logApiError(...)` nos pontos de erro de API. `console.log` de debug pode ser removido diretamente (não logar em produção).

Exceções aceitáveis: `console.error` em `signalr.ts` (infra) e `pantryNotifications.ts` (serviço de SO).

#### A-5 · SMELL-1 residual — Avaliar `showMessage.ts`
**Arquivo:** `frontend/src/utils/showMessage.ts`

A centralização foi feita mas a heurística de string permanece. **Opção A (recomendada):** Manter `showMessage` como está — é melhor que o padrão anterior espalhado. **Opção B:** Remover `showMessage` e passar o tipo explicitamente em cada call site (~40 chamadas).

Decisão: Deixar como está a menos que o usuário queira eliminar completamente a heurística.

---

### Fase B — Refatoração média (~3-4h) · Dia 2

#### B-1 · SMELL-7 — Remover `<style>` tags de componentes JSX
**Arquivos:** `frontend/src/components/Layout.tsx` e `frontend/src/pages/SettingsPage.tsx`

- Mover os blocos `<style>{...}</style>` para `frontend/src/index.css`
- Verificar se há classes em conflito antes de mover

#### B-2 · SMELL-11 — Limpar campos de compatibilidade nos tipos
**Arquivo:** `frontend/src/types/responses.ts`

Os tipos têm campos duplicados: `protein`/`proteins`, `fat`/`fats`, `macros`/`macrosPer100`/`macronutrients`. O `macroCalculator.ts` já lida com a normalização. Limpar os tipos — mas **verificar primeiro** se o backend ainda retorna ambos os campos antes de remover os aliases.

**Atenção:** Só remover alias se confirmado que o backend **não** retorna mais o campo antigo. Se o backend ainda retorna `proteins`, manter o tipo, apenas remover o comentário `// Compatibility`.

#### B-3 · SMELL-4 — Reduzir `as any` nas áreas críticas
**Arquivos:** `frontend/src/services/api.ts` (19 ocorrências) e `frontend/src/pages/DietPage.tsx` (26 ocorrências)

- `api.ts`: tipar os retornos de `profilesApi` com os DTOs de `responses.ts`
- `DietPage.tsx`: tipar `weeklyPlan` corretamente para evitar `(weeklyPlan as any)?.entries`
- Não é necessário atingir 0 — reduzir os `as any` em pontos de contrato de API é suficiente

#### B-4 · SMELL-2 — OCR de tabela nutricional (fake)
**Arquivo:** `frontend/src/pages/DietPage.tsx:443-460`

O `handleOcrUpload` usa `setTimeout` com dados fixos. **Duas opções:**

- **Opção A (recomendada):** Remover o botão "Escanear Tabela Nutricional (OCR)" e a função `handleOcrUpload` até que uma implementação real esteja pronta
- **Opção B:** Implementar OCR real — criar endpoint no backend (`POST /diet/ocr-nutrition`) que recebe a imagem e chama Gemini com prompt para extrair macros da tabela nutricional

---

### Fase C — God Components (~6-8h) · Dia 3

> Esta fase é a mais trabalhosa e de maior risco. Fazer um componente por vez e testar.

#### C-1 · ARCH-2 — Decompor ShoppingListPage (1445 linhas)
**Arquivo:** `frontend/src/pages/ShoppingListPage.tsx`

Extrair para `frontend/src/components/shopping/`:
- `ShoppingChecklist.tsx` — lista de itens com check/uncheck, edição inline
- `PurchaseHistory.tsx` — histórico de compras com totais
- `ExpensesReport.tsx` — relatório de gastos por categoria
- `NfceScanner.tsx` — scanner de cupom fiscal (OCR)
- `CoShoppersBadge.tsx` — badge de presença de outros compradores

Manter `ShoppingListPage.tsx` como orquestrador com no máximo ~200 linhas.

#### C-2 · ARCH-3 — Decompor DietPage (991 linhas)
**Arquivo:** `frontend/src/pages/DietPage.tsx`

Extrair para `frontend/src/components/diet/`:
- `DietDiary.tsx` — diário de refeições do dia (log entries)
- `WeeklyMealPlan.tsx` — planner semanal com drag-and-drop de receitas
- `MacroGoalsForm.tsx` — formulário de metas de macros
- `NutritionOcrForm.tsx` — formulário de adição manual + OCR

#### C-3 · ARCH-4 — Decompor SettingsPage (869 linhas)
**Arquivo:** `frontend/src/pages/SettingsPage.tsx`

Extrair para `frontend/src/components/settings/`:
- `FamilySettingsSection.tsx` — gerenciar família, membros, código de convite
- `AccountSettingsSection.tsx` — trocar senha, excluir conta, exportar dados (LGPD)
- `ProfileSettingsSection.tsx` — nome, foto, preferências de perfil
- `NotificationSettingsSection.tsx` — permissões de notificação, tema

---

### Fase D — Limpeza final (~2-3h) · Dia 4

#### D-1 · SEC-3 — Dados sensíveis no localStorage
**Contexto:** `currentUser` (com `role`, `allowedTabs`, `email`, `familyId`) ainda vai para `localStorage`. O `AuthContext` centralizou o acesso, mas o armazenamento persiste.

- **Opção A:** Migrar `currentUser` de `localStorage` para `sessionStorage` (dados somem ao fechar o browser — mais seguro, sessão não persiste entre abas/reaberturas)
- **Opção B:** Manter `localStorage` mas armazenar apenas o mínimo (`id`, `name`) — dados de permissão viriam do JWT claim e seriam relidos do backend quando necessário

#### D-2 · SMELL-6 — CSS inline excessivo
**Arquivos:** Todos os arquivos de page/componente

Não é viável refatorar tudo de uma vez. **Abordagem incremental:**
- Criar classes CSS utilitárias para os padrões mais repetidos (flex + gap, card containers, button variants)
- Aplicar ao longo das refatorações das fases B e C
- Não fazer um PR separado só de CSS

#### D-3 · NEW-3 — Backend: null checks redundantes no AuthController
**Arquivo:** `backend/Controllers/AuthController.cs`

O padrão `var userId = _userContext.UserId; if (userId == null) throw BadRequest(...)` aparece 14+ vezes em endpoints com `[Authorize]`. O JWT garante que o claim existe — o null check é defensivo mas repetitivo.

- Criar um método helper `GetRequiredUserId()` no controller base ou em `AuthController` que faz o null check e throw em um único lugar
- Substituir os 14+ locais pela chamada ao helper

---

## Itens Intencionalmente Fora do Plano

- **SMELL-6 (CSS inline)**: muito espalhado para refatorar isoladamente — fazer junto com os god components
- **SMELL-4 (as any) completo**: atingir 0 ocorrências exigiria tipagem de toda a API Capacitor — não vale o esforço agora

---

## Checklist de Progresso

### Fase A ✅ Concluída
- [x] A-1 · SMELL-3 residual (`pantryNotifications.ts` + `SettingsPage.tsx`)
- [x] A-2 · ARCH-6 residual (import ordering em `App.tsx`)
- [x] A-3 · ARCH-7 (`types/requests.ts` deletado)
- [x] A-4 · NEW-1 (console.log removidos; console.error em api.ts → logApiError)
- [x] A-5 · SMELL-1 (showMessage mantido — opção A)

### Fase B ✅ Concluída
- [x] B-1 · SMELL-7 (`<style>` tags → index.css)
- [x] B-2 · SMELL-11 (campos de compatibilidade removidos; usos atualizados em 6 arquivos)
- [x] B-3 · SMELL-4 (`as any` removido de api.ts e DietPage.tsx)
- [x] B-4 · SMELL-2 (OCR real implementado: backend POST /diet/ocr-nutrition + Gemini)

### Fase C ✅ Concluída
- [x] C-1 · ARCH-2 (ShoppingListPage 1445→369 linhas; componentes em `components/shopping/`)
- [x] C-2 · ARCH-3 (DietPage 991→222 linhas; componentes em `components/diet/`)
- [x] C-3 · ARCH-4 (SettingsPage 869→205 linhas; componentes em `components/settings/`)

### Fase D
- [ ] D-1 · SEC-3 (localStorage → sessionStorage)
- [ ] D-2 · SMELL-6 (CSS inline — incremental com fases B/C)
- [ ] D-3 · NEW-3 (Backend AuthController helper)
