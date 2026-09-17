# HomeSync — contexto para o Claude Code

Leia este arquivo antes de mexer no projeto. Ele resume o que não dá para deduzir só do código:
escopo, restrições ditas pelo dono do projeto, convenções do front e pendências conhecidas.

## O que é

App de cozinha para famílias. Funcionalidades: lista de compras colaborativa em tempo real
(SignalR, várias pessoas marcando itens ao vivo), despensa, receitas (com baixa na despensa ao
cozinhar), controle de gastos (manual ou por OCR de nota fiscal via Gemini) e administração da
família. Web e mobile (Capacitor) **no mesmo código do front** — decisão tomada em 2026-09-16,
não criar um app mobile separado.

## Estrutura

| Pasta | O que é | Como rodar |
| --- | --- | --- |
| `frontend/` | React 19 + Vite + Capacitor, i18n (pt-BR/en), fila offline em IndexedDB | `npm run dev` (porta 5173, ver `.claude/launch.json`) |
| `backend/` | .NET 10, CQRS caseiro (`MediatorBus`), EF Core + PostgreSQL, Redis, SignalR | `dotnet run` (precisa de SDK .NET 10) |
| `system-admin/` | Painel React de monitoramento | `npm run dev` |

## Restrições do dono do projeto

- `system-admin/` roda **somente local**. Não reportar vazamentos nem vulnerabilidades dele.
- **SSO** (`AuthController.GoogleLogin`, botão Google desabilitado em `AuthCard`) está em
  desenvolvimento: no máximo um overview, não mexer.
- Ideia futura: ao iniciar uma compra, dividir a mesma lista por seção (limpeza / açougue) entre
  duas pessoas. A lista original continua sendo a fonte da verdade — pensar em *atribuição* por
  subtag na sessão de compra, não em listas duplicadas.

## Ambiente de desenvolvimento (máquina do dono)

- Não há `dotnet` nem `git` no PATH do shell usado pelo Claude. O backend só é validado por leitura;
  commits são feitos pelo dono.
- O `.env` do front aponta para um túnel ngrok. Em `localhost` a função `getApiBase()` cai para
  `/api/v1`, então as telas carregam em modo degradado (offline) sem backend — útil para revisar
  layout. Para simular login, grave `currentUser`, `jwtToken`, `refreshToken` e `activeProfileId`
  no `localStorage`.

## Verificação obrigatória no front

Rode os três antes de encerrar qualquer mudança em `frontend/`:

```bash
cd frontend; npm run typecheck; npm run lint; npx jest
```

Estado de referência (2026-09-16): typecheck limpo, lint com 0 erros, 22 suítes / 197 testes.
A URL da API é lida de `globalThis.__HOMESYNC_API_BASE__` (injetada pelo `define` do Vite) —
**não reintroduzir `import.meta`** em código importado pelos testes, o ts-jest não suporta.

## Convenções do front (design system)

A inconsistência visual entre telas vinha de classes utilitárias com valor literal
(`u-font-size-0-72rem`, `u-background-rgba-…`) e de controles com alturas diferentes. Isso foi
removido. Regras para código novo:

- **Nunca** criar classes `u-*` com valor literal nem `style={{}}` para espaçamento/fonte. Usar os
  tokens de `index.css`: `--text-xs…--text-2xl`, `--space-*`, `--control-h` (44px),
  `--control-h-sm` (36px), superfícies `--bg-soft`, `--accent-soft`, `--danger-soft` etc.
- Todo input, select e botão tem a **mesma altura** (`--control-h`). Botão só-ícone usa
  `btn btn-icon`. Tamanho pequeno: `btn-sm` / classe `control-sm`.
- Componentes em `frontend/src/components/ui/` (exportados por `ui/index.ts`):
  - `PageHeader` — título/subtítulo/ações de página (única forma de cabeçalho).
  - `FormField` — rótulo + controle + erro (erro em vermelho, via `error=`).
  - `ActionRow` — fila de botões que quebra linha no celular (substitui `u-flex-1 u-white-space-nowrap`).
  - `Dialog` — única sobreposição: `variant="sheet" | "center" | "drawer"`, `footer=` para botões,
    fecha com Esc, prende foco, trava rolagem. `Modal` e `ConfirmDialog` são wrappers dele.
  - `NumberInput` — campo numérico (texto + teclado decimal). Parse com `utils/number.parseDecimal`
    (aceita vírgula e ponto). Não usar `type="number"` nem `valueAsNumber`.
- Layout: `form-row form-row--2|3|4` (1 coluna no celular), `input-group` (input + botão na mesma
  linha), `list-row` (linha de lista com texto que encolhe e ações fixas), `stack`, `row`,
  `notice notice--danger|warning|success|info`, `progress`, `chip-scroller`.
- Datas de formulário em `yyyy-mm-dd` **local**: `utils/localDate.ts`. Nunca
  `toISOString().split('T')[0]`.
- Textos sempre via i18n (`frontend/src/i18n/locales/{pt-BR,en}`). O lint avisa strings literais.

## Pendências conhecidas (backend, ainda não corrigidas)

Levantadas em 2026-09-16, em ordem de impacto:

1. Importar nota fiscal (`NfceImportModal`) cria itens de compra com `isChecked: true`, mas
   `CreateShoppingItemCommand` zera a flag e não gera `PurchaseRecord` → a nota não entra em Gastos.
   Precisa de um endpoint que crie o registro de compra e abasteça a despensa na mesma transação.
2. Conciliar nota (`ReceiptReconciliationPage`) não tem endpoint; a tela hoje só avisa.
3. `PUT /shopping/{id}` substitui o item inteiro com a cópia do cliente (last-write-wins entre
   compradores). Ideal: `PATCH …/check` só com `isChecked`.
4. `FinishShoppingListCommand` soma quantidades na despensa sem converter unidade (500 g + 1 kg)
   e cria tudo como tipo `Food`. `UnitConverterService` já existe.
5. `RecipesController.Cook` emite `PantryUpdated` antes do handler em background dar a baixa.
6. `RecipeAvailabilityCalculator` compara quantidades sem conversão de unidade.
7. `ShoppingItemCheckedBusinessHandler` incrementa `TimesBought` a cada marcação, não por compra.
8. `JoinFamilyCommand` não transfere admin da família antiga.
9. Unidades: lista usa `un`, despensa e receitas usam `unidade`.

Front: `CookingMode` ainda usa CSS próprio (`CookingMode.module.css` / `.styles.ts`) e não foi
migrado para o design system.
