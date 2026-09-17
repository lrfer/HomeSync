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

- `dotnet` (SDK 10), `git` e `docker` **estão** no PATH do shell do Claude desde 2026-09-17.
  O backend pode e deve ser compilado e testado (`dotnet build`; `cd backend/Tests && dotnet test`;
  `cd backend/Tests/Integration && dotnet test`). Commits continuam sendo do dono.
- `dotnet ef` é tool global: se não estiver no PATH, `export PATH="$PATH:$HOME/.dotnet/tools"`.
- Em `localhost` sem `VITE_API_BASE_URL`, `getApiBase()` cai para `/api/v1` e as telas carregam em
  modo degradado (offline) sem backend — útil para revisar layout. Para simular login, grave
  `currentUser`, `jwtToken`, `refreshToken` e `activeProfileId` no `localStorage`.

### Testar no celular — sem ngrok (mudou em 2026-09-17)

O túnel ngrok não é mais necessário e **não deve** ser usado como padrão: expor o backend de
Development publicamente era o que transformava os atalhos de auth em bypass alcançável pela
internet. Use a LAN:

1. Descubra o IP da máquina (`ipconfig` → algo como `192.168.0.42`).
2. No `frontend/.env`: `VITE_API_BASE_URL=http://192.168.0.42:5000/api/v1`
3. `npm run dev` (o Vite já escuta em `0.0.0.0` via `server.host: true`) e abra
   `http://192.168.0.42:5173` no celular.
4. APK/Capacitor: `android/app/src/main/res/xml/network_security_config.xml` libera cleartext
   **só** para faixas locais — inclua o seu IP lá se não estiver.

Se precisar mesmo de túnel (testar fora de casa), ligue-o sabendo que os atalhos de dev continuam
desligados por padrão (ver abaixo) — não os habilite com o túnel de pé.

### Atalhos de auth de desenvolvimento (`DevAuth`)

Antes, `ASPNETCORE_ENVIRONMENT=Development` ligava de uma vez identidade falsa por header, seed
anônimo e perfil ativo arbitrário. Agora cada um é uma flag independente em
`backend/Architecture/Security/DevAuthOptions.cs`, **default `false` mesmo em Development**:

| Flag | O que libera |
| --- | --- |
| `DevAuth:AllowHeaderIdentity` | `X-User-Id` / `X-Family-Id` / `X-User-Role` e `?userId=` como identidade |
| `DevAuth:AllowAnonymousSeed` | `POST /api/v1/seed` sem autenticação |
| `DevAuth:AllowArbitraryActiveProfile` | honra qualquer `X-Active-Profile-Id` sem checar o dono |

Ligar qualquer uma fora de Development **derruba a aplicação no startup**, de propósito.

## Verificação obrigatória no front

Rode os três antes de encerrar qualquer mudança em `frontend/`:

```bash
cd frontend; npm run typecheck; npm run lint; npx jest
```

Estado de referência (2026-09-17): typecheck limpo, lint com 0 erros / 12 warnings,
22 suítes / 198 testes. No backend: **642 testes unitários** e **71 de integração**.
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

## Decisões de backend (fluxo de compras) — corrigido em 2026-09-16

Nove pendências foram fechadas nessa data. O que ficou como regra:

- **Marcar item** vai por `PATCH /shopping/{id}/check` (`SetShoppingItemCheckedCommand`), nunca
  pelo PUT completo: o PUT sobrescrevia preço/categoria editados por outro comprador.
- **Compra fora da lista** (nota fiscal/OCR, manual) vai por `POST /shopping/purchases`
  (`RecordPurchaseCommand`): abastece a despensa e grava o `PurchaseRecord` na mesma transação,
  itens com `WasPlanned=false`. Nunca criar `ShoppingItem` "já marcado" (o servidor zera a flag).
- **Conciliação da nota** vai por `PUT /shopping/purchases/{id}/items`
  (`ReplacePurchaseRecordItemsCommand`); lista vazia apaga o registro. A despensa acompanha a
  diferença entre as linhas antigas e novas (`IPantryRestockService.RestockAsync`/`DeductAsync`).
- **Reabastecer a despensa** só via `IPantryRestockService` (`Features/Shopping/Services`): mescla
  por nome, converte unidade quando o item já existe em outra, normaliza unidade
  (`PantryRestockService.NormalizeUnit`: `un` → `unidade`, `l` → `L`) e usa tipo por tag
  (`PantryTypeHeuristics`: "limpeza" → Cleaning, "higiene" → Hygiene).
- **Histórico de recompra** (`PurchaseHistory`) só cresce com `ShoppingItemsPurchasedEvent`
  (finalização/nota), tratado por `ShoppingItemsPurchasedHandler`. Não reagir a marcação.
- **Broadcast após commit**: handler de evento em background que precisa avisar o SignalR usa
  `IPostCommitQueue.Enqueue(...)`; o `BackgroundEventProcessor` drena a fila depois do commit.
  Ex.: `RecipeCookedEventHandler` manda `PantryUpdated` só depois da baixa persistida.
- `RecipeAvailabilityCalculator` converte unidade (recebe `IUnitConverterService`; tem ctor sem
  parâmetros para testes). `JoinFamilyCommand` transfere o admin da família antiga antes de trocar.
- Testes de integração espelham a DI manualmente em **DOIS** lugares:
  `Tests/Integration/IntegrationServiceProvider.cs` **e** `BuildTestServiceProvider` dentro de
  `Tests/Integration/CqrsPipelineIntegrationTests.cs`. Serviço novo consumido por handler tem que
  ser registrado nos dois, senão só um subconjunto dos testes quebra.
- Exclusão de conta (`DeleteUserAccountCommand`) e exportação (`ExportUserDataQuery`) devem
  cobrir TODA entidade com `ProfileId`/`OwnerId`/`UserId` — ao criar entidade nova, incluir lá.

## Modelo de tenancy — reescrito em 2026-09-17

`ProfileId` acumulava dois papéis com tempos de vida diferentes ("perfil/usuário dono"). Foram
separados:

- **`ProfileId` = fronteira de inquilinato.** Qual casa possui o dado (`FamilyId ?? UserId`).
  Nunca vazio numa request autenticada.
- **`CreatedByUserId` = autoria.** Quem criou. Anulável: vira `null` na exclusão de conta.
  Existe em `Recipe`, `PantryItem`, `ShoppingItem` e `Tag`, espelhando o que `PurchaseRecord` já
  fazia com `FinishedByUserId`. **Update precisa preservá-lo do registro existente** — o DTO não o
  carrega, então sem isso o `Map` traz `null` e o dado perde o autor a cada edição.

Consequências, todas cobertas por teste:

- **Entrar numa família migra o dado solo** (`IHouseholdDataMigrationService`). Antes o dado com
  `ProfileId = UserId` virava órfão invisível no instante do join.
- **Excluir a conta com família transfere o patrimônio compartilhado** (receitas, despensa,
  compras, tags) para a casa e anonimiza a autoria. Sem família, apaga. **Dado pessoal
  (`DietLog`, `MealPlan`) é sempre apagado** — não vira patrimônio da casa.
- Migrar colide em índice único: `Tag` (perfil, escopo, pai, nome) e `PurchaseHistory`
  (perfil, nome) têm mescla explícita no serviço. Ao adicionar entidade com índice único por
  perfil, tratar lá também.
- `DeleteManyAsync` só marca `RemoveRange` no change tracker. **Não reconsulte e dê `Update` nas
  mesmas entidades depois de apagá-las** — isso as vira de `Deleted` para `Modified` e ressuscita
  o que foi apagado.
- Queries são **fail-closed**: use `_userContext.GetRequiredActiveProfileId()` (lança 403 se
  vazio), nunca `string.IsNullOrEmpty(profileId) || ...`, que o EF traduz para SQL sem WHERE e
  devolve as linhas de todas as famílias.

Essas alterações de backend foram escritas SEM compilar (sem SDK na máquina). Primeiro passo ao
ter `dotnet`: `cd backend; dotnet build; dotnet test`.

## Pendências conhecidas

**Ação manual pendente do dono (2026-09-17):** segredos reais estão no histórico do git e
continuam recuperáveis em qualquer clone — `backend/appsettings.json` foi commitado com um PAT do
GitHub (`ghp_yGrcnfpZ…`) e um JWT secret. O arquivo foi removido do índice (`git rm --cached`),
mas **isso não limpa o histórico**. É preciso: (1) revogar o PAT no GitHub, (2) rotacionar o JWT
secret e a senha do admin, (3) expurgar o histórico com `git filter-repo` se o repositório for
ficar público. Nenhuma dessas etapas pode ser feita a partir do código.

Fora isso, nenhuma em aberto em 2026-09-17. O modo cozinha (`components/CookingMode.tsx` +
`recipes/CookingMode.module.css`) mantém um CSS module por ser tela cheia fora do Layout, mas
todo valor vem dos tokens e os botões usam `Button`/`Chip`/`Dialog` — não reintroduzir cores fixas.
