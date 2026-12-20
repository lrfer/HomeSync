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
- **Login com Google**: liberado para desenvolvimento em 2026-09-18 — ver seção própria abaixo.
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

### Testar no celular — inclusive de OUTRA rede (mudou em 2026-09-17)

Os testes no celular costumam ser feitos com o aparelho em **outra rede** (não na LAN do PC) —
por isso existia o ngrok. A arquitetura agora é: **uma porta só para fora, a 5173 do Vite.**

- O dev server encaminha `/api` (e o WebSocket do SignalR) para o backend (`server.proxy` no
  `vite.config.ts`, alvo `VITE_DEV_API_TARGET`, padrão `http://localhost:5000`).
- O backend do docker-compose publica a 5000 **só em `127.0.0.1`**. Ninguém de fora fala com ele
  direto — nem da LAN. Não volte a publicá-la na rede.
- Com `VITE_API_BASE_URL` **vazio** no `.env`, o front usa `/api/v1` relativo: a mesma URL funciona
  no PC, na LAN e por túnel, sem CORS.
- O Vite 6 bloqueia `Host` desconhecido (DNS rebinding). Túneis conhecidos (`.ts.net`,
  `.ngrok-free.app`, `.trycloudflare.com`) já estão liberados em `server.allowedHosts`; outros via
  `VITE_DEV_ALLOWED_HOSTS`.

**Outra rede — recomendado: Tailscale.** VPN mesh privada (grátis para uso pessoal), sem expor nada
à internet:

1. Instale o Tailscale no PC e no celular, mesma conta.
2. No PC: `npm run dev` e depois `tailscale serve --bg 5173`.
3. No celular: abra `https://<nome-do-pc>.<sua-tailnet>.ts.net` — HTTPS com certificado válido.
4. **APK**: `VITE_API_BASE_URL=https://<nome-do-pc>.<sua-tailnet>.ts.net/api/v1 npm run build`,
   depois `npx cap sync android`. Por ser HTTPS válido, não precisa liberar cleartext.

Se o HMR não recarregar pelo túnel, defina `VITE_HMR_CLIENT_PORT=443`.

**Tailscale em Docker (em uso desde 2026-09-18 — nada instalado no Windows):** o serviço
`tailscale` do `docker-compose.yml` (perfil `tunnel`) publica o **front do Docker** (porta 3000 →
nginx, que repassa `/api` e o WebSocket) em `https://homesync.tailbf2752.ts.net`, só na tailnet do
dono. Subir: `docker compose --profile tunnel up -d tailscale`. Chave em `TS_AUTHKEY` no `.env`
(o registro fica no volume `tailscale-state`; a chave pode ser revogada depois). APK de teste:
`VITE_API_BASE_URL=https://homesync.tailbf2752.ts.net/api/v1 npm run build`, `npx cap sync android`,
`cd android && ./gradlew assembleDebug` (JDK 21 e Android SDK 36 em `C:Androidandroid-sdk` já
instalados). Mudou o front → reconstruir a imagem `frontend` **e** o APK.

**Alternativas** quando quem testa não pode instalar nada: `cloudflared tunnel --url
http://localhost:5173` ou ngrok apontado para a **5173** (nunca mais para a 5000). São públicos:
exija login no próprio túnel (Cloudflare Access / auth do ngrok) e **não** ligue nenhuma flag
`DevAuth` com o túnel de pé.

**Mesma LAN:** `http://<ip-do-pc>:5173`. Para APK em LAN (HTTP), o
`android/app/src/main/res/xml/network_security_config.xml` libera cleartext só para faixas locais —
inclua seu IP lá.

### Atalhos de auth de desenvolvimento (`DevAuth`)

Antes, `ASPNETCORE_ENVIRONMENT=Development` ligava de uma vez identidade falsa por header, seed
anônimo e perfil ativo arbitrário. Agora cada um é uma flag independente em
`backend/Architecture/Security/DevAuthOptions.cs`, **default `false` mesmo em Development**:

| Flag | O que libera |
| --- | --- |
| `DevAuth:AllowHeaderIdentity` | `X-User-Id` / `X-Family-Id` / `X-User-Role` e `?userId=` como identidade |
| `DevAuth:AllowSelfSeed` | qualquer usuário logado roda `POST /api/v1/seed` para popular o **próprio** perfil (sem a flag, só SystemAdmin) |
| `DevAuth:AllowArbitraryActiveProfile` | honra qualquer `X-Active-Profile-Id` sem checar o dono |

Ligar qualquer uma fora de Development **derruba a aplicação no startup**, de propósito.

## Verificação obrigatória no front

Rode os três antes de encerrar qualquer mudança em `frontend/`:

```bash
cd frontend; npm run typecheck; npm run lint; npx jest
```

Estado de referência (2026-10-15, divisões de treino): typecheck limpo, lint com 0 erros / 12 warnings,
27 suítes / 255 testes. No backend: **705 testes unitários** e **93 de integração**.

Para revisar layout sem backend nem risco de logout: a config `frontend-noapi` do
`.claude/launch.json` sobe o Vite na 5174 com o proxy de `/api` apontado para uma porta morta.

**PWA desativado** (2026-09-17): o mobile é o app Capacitor. Não há mais manifest nem registro de
service worker. O `public/sw.js` é um *kill switch* que desregistra o SW antigo de quem ainda o
tem — pode ser removido depois de algumas semanas. O `index.html` **não pode ter `<script>`
inline** (a CSP do nginx é `script-src 'self'`); há um teste guardando isso.

Sessão no cliente: **um único** ponto de encerramento, `endSession(reason)` em
`services/api/core.ts`. `'logout'` apaga tudo, inclusive a fila offline; `'expired'` (401) preserva
a fila, que é carimbada com o dono e nunca sobe com o token de outro usuário. Ação **sem dono**
(legada) nunca sobe e é apagada no próximo login (`purgeForeignQueueActions`). Não criar outro
caminho de logout.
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
  **R24-B1:** o PUT agora **ignora** `IsChecked` (preserva o do banco) — com a tela desatualizada,
  editar o preço desmarcava o item que outro comprador tinha acabado de marcar. Marcação feita
  offline entra na fila como `CHECK_SHOPPING` (só a flag) e sobe pelo mesmo PATCH, nunca por PUT.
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

- **Dado pessoal usa o UserId como escopo, nunca a casa.** `DietLog` e `MealPlan` são escopados
  por `_userContext.GetRequiredPersonalScopeId()` (= UserId). R23-D1: antes usavam o perfil ativo
  (FamilyId), e dois membros no mesmo dia editavam o MESMO diário — o índice único é
  (ProfileId, Date). Toda entidade pessoal nova segue esta regra.

## Eventos de domínio — outbox transacional (2026-09-17)

- Handler de comando publica via `IDomainEventDispatcher.Publish`; o `MediatorBus` grava os eventos
  na tabela `OutboxMessages` **dentro da transação do comando mais externo**. Evento e estado
  commitam juntos; se o commit falha, o evento some junto.
- `OutboxProcessor` (hosted service) reivindica com `FOR UPDATE SKIP LOCKED` + lease, roda os
  handlers e marca `ProcessedAt` **no mesmo SaveChanges** dos efeitos. Falha de qualquer handler
  reprocessa a mensagem inteira (nada parcial). Após 5 falhas vira dead-letter com `LastError`.
- Garantia **pelo menos uma vez**: handler de evento deve tolerar rodar de novo.
- Cada reivindicação gera um `LeaseId`; a marca de processado é um UPDATE condicional a ele, na
  mesma transação dos efeitos. Lease perdido (handler lento, outra réplica pegou) → rollback, sem
  efeito duplicado e sem contar tentativa.
- Tipo de evento novo precisa ser serializável por System.Text.Json (parâmetros do construtor com o
  mesmo nome das propriedades) e ter `OccurredOn { get; init; }`. Só tipos do assembly da API
  entram (lista branca no `OutboxSerializer`).
- Mensagens processadas saem após 7 dias (`ExpiredTokenCleanupService`); dead-letters ficam.
- Broadcast SignalR tem **backplane Redis** quando há `ConnectionStrings:Redis` — seguro com
  réplicas.

## Divisões de treino (2026-10-15)

Modelo tirado da API pública oficial do Hevy (`api.hevyapp.com/docs`: `routine_folders` →
`routines` → `exercises` → `sets`). **Não** veio de descompilar o app — não fazer isso.

- `WorkoutSplit` (= pasta do Hevy) com `Routines` em JSON (`text`), como `MealPlan.Entries`.
  Ordem das rotinas/exercícios/séries = posição na lista. Tipos de série e grupos musculares são
  vocabulário fechado (`WorkoutSetTypes`, `MuscleGroups`), espelhado em `utils/workoutSplit.ts`.
- **Dado pessoal**: escopo `GetRequiredPersonalScopeId()`; apagado na exclusão de conta, incluído
  na exportação (que agora também leva `MealPlans`, que faltava).
- Divisão nova entra na posição 0 e empurra as outras (comportamento do Hevy). A posição só muda
  por `PUT /workouts/splits/order`, que exige **exatamente** todos os ids do usuário; o PUT de
  conteúdo preserva a posição do banco (mesmo motivo do R24-B1: tela desatualizada).
- Divisão de outro usuário responde 404, não 403. Rotas sob a política `RequiresDiet`; no front é
  a 3ª sub-aba da Dieta.
- **Próximo passo combinado:** registrar o treino feito (sessão a partir de uma rotina) e lançar
  o gasto estimado no saldo calórico do `DietLog`.

## Login com Google (2026-09-18)

- `POST /auth/google-login` recebe **só** o ID token; `GoogleSignInCommand` valida no servidor
  (`IGoogleIdTokenValidator`, audiência = `GoogleAuth:ClientIds`). Vazio → 503, botão desabilitado.
- Resolve por `User.GoogleSubject` (índice único parcial) → senão por e-mail → senão cria sem senha
  (via `CreateUserCommand` com `Password: null`, mesmas regras de papel/abas do cadastro).
- Decisões do dono: **vínculo automático** com conta de senha de mesmo e-mail, **só** com
  `email_verified`; e-mail já ligado a OUTRO sub → 409. **Sem TOTP** no caminho do Google.
- Web: botão oficial do GIS (`components/auth/GoogleSignInButton`, script externo carregado sob
  demanda; client ID via `VITE_GOOGLE_CLIENT_ID` → `__HOMESYNC_GOOGLE_CLIENT_ID__`). CSP do nginx
  libera `accounts.google.com/gsi/` (script, style, frame, connect) — nada além disso.
- **Pendente:** plugin nativo no APK (o GIS não roda no WebView; hoje o botão fica desabilitado
  no app) e os client IDs reais (Web + Android com SHA-1), que o dono cria no Google Cloud Console.
  Conta criada pelo Google define senha por "esqueci a senha".

## Autenticação — lockout (2026-09-17)

- `ILoginAttemptTracker`: dois níveis — (e-mail, IP) com limite 8 e e-mail global com limite 40,
  janela FIXA de 15 min a partir da 1ª falha. Com Redis usa `INCR` atômico
  (`RedisLoginAttemptTracker`); sem Redis, em memória (`InMemoryLoginAttemptTracker`).
- Falha de **código TOTP** conta nos mesmos contadores da senha. O contador só zera na autenticação
  **completa** (senha sem 2FA, ou verify-totp bem-sucedido) — nunca só por acertar a senha.
- **Código TOTP não vale duas vezes** (`TotpReplayGuard`): o último passo aceito por usuário fica
  no cache por 3 min; código reusado conta como falha. A confirmação de ativação também grava.
- `InMemoryLoginAttemptTracker` varre contadores vencidos a cada 256 falhas (chaves vêm de quem ataca).
- Nos testes de integração, serviços novos entram nos dois espelhos de DI; o
  `IntegrationServiceProvider.Build(..., configure)` aceita sobreposições (ex.: dispatcher real).

## Pendências conhecidas

**Ação manual pendente do dono (2026-09-17):** segredos reais estão no histórico do git e
continuam recuperáveis em qualquer clone — `backend/appsettings.json` foi commitado com um PAT do
GitHub (`ghp_yGrcnfpZ…`) e um JWT secret. O arquivo foi removido do índice (`git rm --cached`),
mas **isso não limpa o histórico**. É preciso: (1) revogar o PAT no GitHub, (2) rotacionar o JWT
secret e a senha do admin, (3) expurgar o histórico com `git filter-repo` se o repositório for
ficar público. Nenhuma dessas etapas pode ser feita a partir do código.

**Tempo real ponta a ponta (2026-09-18):** `Tests/Integration/RealtimeShoppingSyncTests.cs` sobe a
API INTEIRA (`HomeSyncApiFactory`, `WebApplicationFactory<Program>`) num banco próprio do container,
rodando `MigrateAsync` — então todo run também prova que as migrations aplicam limpas. Conecta
compradores reais pelo SignalR (long polling) e cobre: aviso com item/autor, isolamento entre
famílias, presença sem identidade forjada, marcações simultâneas, edição com tela desatualizada e
finalização. Fluxo novo de tempo real ganha caso lá.

Fora isso, nenhuma em aberto em 2026-09-18 (integração e migrations verificadas com o Docker de volta). O modo cozinha (`components/CookingMode.tsx` +
`recipes/CookingMode.module.css`) mantém um CSS module por ser tela cheia fora do Layout, mas
todo valor vem dos tokens e os botões usam `Button`/`Chip`/`Dialog` — não reintroduzir cores fixas.
