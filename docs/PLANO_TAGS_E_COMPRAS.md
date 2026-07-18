# Plano — Tags em 2 níveis, Co-op Shopping e Conciliação de Nota Fiscal

> Documento de retomada. Desenho **fechado e aprovado pelo dono** em 2026-07-18.
> Nada deste plano foi implementado ainda — o repo está em `793886c` (só bugfixes).
> Ler junto: `.claude` memória `next-steps-homesync` e `committee-process-homesync`.

---

## 1. Decisões já tomadas (não reabrir sem motivo)

| # | Decisão | Consequência |
|---|---|---|
| D1 | **Tag principal É a lista.** Unifica `ShoppingItem.ListName` + `Tags[]` num caminho único | Tira as listas do `localStorage` para o servidor |
| D2 | **Máximo 2 níveis**: principal → subtag | `ParentId` só aceita tag de nível 1 |
| D3 | **Um item pertence a UM caminho só** | Elimina `isPrimary`/"também em" do overlay; cada item cai em 1 drawer |
| D4 | **"Geral" é semeada por perfil**; item sem tag cai nela | Quem nunca abre configuração tem a experiência de hoje |
| D5 | **Unicidade**: principal única por perfil (case-insensitive); subtag única dentro do pai | "Mercado→Carne" e "Açougue→Carne" coexistem |
| D6 | **Marcar item persiste IMEDIATAMENTE** (não mais estado local até sair) | É o que destrava o co-op real |
| D7 | **Finalizar leva só o que foi MARCADO**; não-marcados permanecem na lista | ⚠️ REVISÃO do comportamento atual (hoje apaga tudo) |
| D8 | **Fantasmas**: item finalizado por outro continua visível/riscado para quem ainda compra, **não-interativo e fora do payload de finish** | Evita entrar 2× na dispensa |
| D9 | **Registro de compra por finalização**; conciliação de nota casa por **dia** (pode haver vários registros no dia) | Duas pessoas, dois mercados, duas notas |
| D10 | **Nunca sobrescrever destrutivamente**: guardar o que estava na lista E o que a nota trouxe | Sustenta a reversibilidade |

---

## 2. Estado atual do código (para não redescobrir)

- `ShoppingItem`: `ListName` (string, default "Geral") + `Tags` (`List<string>` → `text[]`).
- **`customListNames` vive só no `localStorage`** (`useShoppingList.ts:14-40`) — listas não são compartilhadas hoje.
- `ShoppingModeOverlay` agrupa por tag e usa `tags[0]` como primária (`isPrimary`), mostrando o item também em outros drawers.
- `useShoppingOverlay` mantém `checkedIds` **local**; só persiste ao sair (`handleConfirmExit`) ou finalizar.
- `FinishShoppingListCommand(listName, checkedIds)`: abastece a dispensa com os marcados e **deleta TODOS** os itens da lista.
- `GetShoppingExpensesQuery` lê `ShoppingItems` por `CheckedAt` ⇒ **finalizar hoje apaga o histórico de gastos**.
- `PurchaseHistory` (`ProfileId`,`Name` citext único, `TimesBought`, `LastBoughtAt`) — alimenta sugestões, **não** serve de histórico de gastos (não tem preço/qtd).
- SignalR: `SyncHub` faz broadcast `ShoppingUpdated` para o grupo do perfil; presença viva em `activeCoShoppers`.
- Já existe e deve ser reusado: `useVoiceDictation`, `pantryApi.parseProductOcr`, `pantryApi.lookupNutrition(barcode)`, `OcrSanitizerService`, `PantryItem.MatchPatterns`, tabela `Synonym`.
- Migrações rodam no startup (`MigrateAsync`, lock no Redis). Testes: back **559** unit + **63** integração, front **189**, admin **10**. IntegrationTests exigem **Docker ligado**.

---

## 3. Fases

### FASE 1 — Modelo de tags + migração  ⏱️ base de tudo

**Backend**
1. `Models/Tag.cs`: `Id`, `Name`, `ParentId?`, `ProfileId`, `Scope` (`shopping|recipe|pantry`), `UsageFrequency`, `Version`.
2. `AppDbContext`:
   - `Name` como `citext`; índice único `(ProfileId, Scope, ParentId, Name)` → cobre D5 nos dois níveis.
   - Guard de 2 níveis: validar no handler que `ParentId` aponta para tag com `ParentId == null` (não dá para expressar em índice).
3. `ShoppingItem`: novo `TagId?` (o caminho único — a subtag, ou a principal se não houver subtag). **Manter `ListName`/`Tags` por ora** (rollback seguro).
4. Migração `TagsTwoLevels`:
   - cria a tabela + índices;
   - **semeia "Geral"** para cada `ProfileId` distinto existente;
   - converte: `ListName` → principal (cria se não existir); `Tags[0]` → subtag daquela principal; demais tags **descartadas** (registrar no log quantas);
   - preenche `ShoppingItem.TagId`.
   - ⚠️ Testar em banco COM dados (o dev tem itens) — ver §5.

**Verificação**: `dotnet build` + unit + **integração com Docker**; conferir no psql que todo item tem `TagId` e que existe exatamente uma "Geral" por perfil.

---

### FASE 2 — Marcação persistente + finish escopado  ⏱️ destrava o co-op

**Backend**
1. `FinishShoppingListCommand(scopeTagId, checkedIds)`:
   - restock + **delete apenas dos MARCADOS** (D7);
   - restringir ao escopo (`TagId` == escopo ou descendente);
   - **gravar o registro de compra** (Fase 3) — ou deixar o gancho pronto.
2. Broadcast já existe (`ShoppingUpdated`); garantir que o payload permita o cliente saber *qual item* mudou (hoje é um sinal seco → o cliente recarrega tudo).

**Frontend**
3. `useShoppingOverlay`: trocar `checkedIds` local por **persistência imediata** (`shoppingApi.update`), com update otimista + rollback (a lógica já existe em `handleToggleCheck`).
4. **Fantasmas** (D8): a sessão tira um retrato ao iniciar; item que sumiu do servidor continua renderizado, riscado, `pointer-events: none`, com marca "finalizado por X"; **excluído** do payload de finish.
5. Modal de finalizar: *"N itens não foram marcados"* → **"Manter na lista" (padrão)** / "Remover". Se `activeCoShoppers` tiver alguém no escopo, **não oferecer "Remover"**.

**Verificação**: teste de integração com 2 "usuários" (dois service providers, mesmo perfil) — A marca, B enxerga; A finaliza, B mantém o fantasma e o finish de B **não** duplica na dispensa.

---

### FASE 3 — Registro de compra persistente  ⏱️ destrava Compras/Gastos

1. `Models/PurchaseRecord.cs` + `PurchaseRecordItem`: `PurchasedAt`, `ProfileId`, `ScopeTagId`, `FinishedByUserId`; itens com `Name`, `Quantity`, `Unit`, `Price`, `WasPlanned` (D: item fora da lista), `SourceShoppingItemId?`.
2. `FinishShoppingListCommand` grava o registro **antes** de deletar.
3. `PurchaseHistory` (aba Compras) e `GetShoppingExpenses` (aba Gastos) passam a ler de `PurchaseRecord` → **param de zerar ao finalizar**.
4. Gastos ganha "R$ X em itens fora da lista" (vem de graça do `WasPlanned`).

---

### FASE 4 — Botão "adicionar durante a compra"  ⏱️ ver §4 (desenho completo)

---

### FASE 5 — Seletor de escopo + menu de tags

1. **Iniciar compras**: se o perfil só tem "Geral" sem subtags → **entra direto** (zero atrito). Se há subtags → faixa `Tudo · Sacolão · Carne` (multi-seleção).
2. **Menu na lista**: 1ª linha = principais (scroll horizontal); ao selecionar, 2ª linha = subtags daquela principal. **Máximo 2 linhas**, nunca mais. Contador por tag (`Hortifruti 4`).
3. **Agrupamento no modo compras**: escopo = principal → drawers por subtag (+ "Sem subtag"); escopo = subtag única → lista plana.
4. **Tags inline** no cadastro: digitar `geral/hortifruti` + Enter cria; nunca bloquear o "Adicionar" por falta de tag.
5. Settings: CRUD de tags para receitas (frequência baixa justifica ficar lá).

---

### FASE 6 — Conciliação de nota fiscal

**Sinais automáticos** (o usuário só valida o suspeito):
1. **Total da nota = checksum.** Soma dos itens ≠ total ⇒ algo foi mal lido. Pega "3x pringles lido como 1x".
2. **A lista é a expectativa.** Cada item lido cai em: ✅ casou · ➕ veio na nota e não estava na lista · ➖ estava na lista e não veio · ⚠️ casou mal (nome fuzzy/preço fora do padrão).
3. **Só ⚠️ e ➖ sobem para revisão.** Tudo verde + total fecha ⇒ botão único "Confirmar tudo".

**Tela**: lista com tudo **já decidido**, decisão visível e trocável em 1 toque; topo mostra `Itens: R$ 87,40 · Nota: R$ 87,40 ✓`.

**Os dois anti-atrito principais**:
- **Reversibilidade**: aplicar a nota é desfazível em 1 toque ⇒ o usuário confia agora e corrige depois.
- **Aprendizado**: correção de match vira `MatchPatterns`/`Synonym` (infra já existe) ⇒ da 2ª nota em diante casa sozinho.

**Matching**: casar por **dia** contra **todos** os `PurchaseRecord` daquele dia (D9).
**Caso não coberto por sinal automático**: IA erra só o nome, com qtd/preço certos (total fecha). Mitigação: cruzar com a lista — item desconhecido com preço equivalente a um item da lista ⇒ propor o vínculo.

---

## 4. Botão "adicionar item durante a compra" (Fase 4, detalhado)

**Onde**: FAB no `ShoppingModeOverlay`, canto inferior, acima da barra de finalizar.

**Padrões que eliminam atrito** (valem para os 3 modos):
- Item entra **já marcado como comprado** (está no carrinho, não faz sentido pedir 2º toque).
- **Herda o escopo atual** — nenhum seletor de tag.
- Default `quantidade 1`, `un`. A nota corrige depois se estiver errado.
- Sempre com **desfazer** no toast.

### Interação
| Gesto | Resultado |
|---|---|
| **Toque** | Abre uma *sheet compacta* com o campo de texto **já focado** + dois ícones visíveis: 🎤 e 📷 |
| **Segurar (long-press)** | Atalho direto para 🎤 **voz** (caso mais comum: mão ocupada) |

> Por que a sheet mostra os ícones em vez de depender só do long-press: gesto escondido não é descoberto. O long-press fica como atalho de quem já sabe — não como único caminho.

### Modo 1 — Manual (toque)
- Campo focado, **autocomplete ativo** (regras da §6).
- Enter/"Adicionar" → cria e **mantém a sheet aberta** com o campo limpo, para entrada em rajada.
- Toast discreto com "desfazer".

### Modo 2 — Voz (🎤 ou long-press)
- Reusa `useVoiceDictation`.
- Precisa de um **parser pt-BR**: `"duas bananas"` → `{ qtd: 2, unidade: un, nome: "banana" }`.
  - números por extenso (um..vinte) + dígitos; unidades (`kg`, `g`, `ml`, `l`, `pacote`, `caixa`…); singular/plural.
  - Sem match de quantidade ⇒ assume 1.
- Mostra o resultado interpretado e **adiciona direto** (com desfazer) — não pedir confirmação, isso é atrito.

### Modo 3 — Câmera (📷)
- **Código de barras** → `pantryApi.lookupNutrition(barcode)` resolve o nome → adiciona.
- Barcode desconhecido → cai para `parseProductOcr` (foto do produto).
- Falhou tudo → abre o modo manual com o que foi lido, sem perder o trabalho.

### Riscos
- Long-press conflita com o **duplo-toque para desmarcar** já existente no overlay: garantir que o FAB não fique sobre os cards.
- Permissões (mic/câmera) negadas ⇒ degradar para manual, sem erro na cara do usuário.

---

## 5. Riscos e armadilhas conhecidas

1. **Migração com dados reais**: o banco de dev tem itens. Testar a migração num dump antes. Índice único falha se houver duplicata ⇒ deduplicar ANTES de criar o índice (padrão já usado em `R20HotIndexes` e `R21DietLogUniquePerDay`).
2. **SQL cru em migração não é exercitado pelos testes** — o fixture usa `EnsureCreated`, não `Migrate`. Revisar à mão (já mordeu uma vez: o `JOIN LATERAL` inválido na R20).
3. **Serviço Scoped novo injetado em handler** ⇒ registrar à mão em `IntegrationServiceProvider`/`BuildTestServiceProvider` (o auto-registro só pega handlers).
4. **Não quebrar o offline**: item criado no modo compras offline vira `temp_` e sincroniza depois — o `TagId` precisa sobreviver ao replay.
5. **D7 muda comportamento existente** — há teste cobrindo o finish; atualizar junto.
6. Rodar **build de UnitTests E IntegrationTests** após qualquer refator de DI.

---

## 6. Autocomplete (proposta aprovada, ainda não implementada)

Hoje `GetShoppingSuggestions` já pontua por catálogo base, sinônimos, histórico (com decaimento por recência), lista/dispensa e receitas, com bônus para "começa com" (1000) > "início de palavra interna" (500) > "contido" (100), menos penalidade por comprimento.

Mudanças acordadas:
- **Forma base em 1º**: se um `BaseIngredient` casa exatamente com o prefixo, ele vai ao topo **fora da pontuação** (hoje o histórico pode empurrar "banana prata" na frente de "banana").
- **Tab completa, não seleciona**: `Tab` preenche com a base e **mantém a lista aberta** com as variações; `Enter` confirma.
- **Mobile não autocompleta sozinho**: nada de preencher no `onChange`; só o toque aplica (usar `isCapacitor()`).
- **Nunca bloquear texto livre**: Enter cria o que foi digitado mesmo sem match.

---

## 7. Ordem sugerida e critério de "pronto"

`Fase 1` → `Fase 2` → `Fase 3` → `Fase 5` → `Fase 4` → `Fase 6`

> Fase 4 (botão) depois da 5 porque ele **herda o escopo** — precisa do seletor existir.
> Fase 6 é a maior e depende da 3 (registro de compra).

**Cada fase só fecha com**: build 0 warnings · UnitTests + IntegrationTests (Docker) verdes · front `npm run build` + jest verdes · commit+push com mensagem `feat:`/`fix:` descritiva.
