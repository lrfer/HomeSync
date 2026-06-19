# Plano de Refatoração — Arquitetura & Código (HomeSync)

> Origem: análise profunda de 2026-06-18 (backend, frontend, system-admin).
> Ordem das fases respeita dependências: **A → B** (B depende do UoW), as demais são independentes.
> Cada fase tem critério de aceite. Rodar a suíte (413 testes backend + Jest frontend) ao fim de cada fase.

---

## Fase A — Unit of Work ✅ CONCLUÍDA (2026-06-18)

**Problema:** cada método do repositório chama seu próprio `SaveChangesAsync`
([SqlRepository.cs:64,90,115,129,139](backend/Repositories/SqlRepository.cs#L64)). Uma ação de negócio
que toca várias tabelas vira vários commits independentes, sem atomicidade. O caso crítico é
`UpdateShoppingItemCommandHandler`, que comita 3× ([ShoppingCommands.cs:163,173,199](backend/Features/Shopping/ShoppingCommands.cs#L163)).
Esse mesmo desenho gera o workaround `trackedEntry` no `UpdateAsync`.

**Passos:**
1. Criar `IUnitOfWork` (`Task<int> CommitAsync(CancellationToken)`) e impl `EfUnitOfWork` que encapsula
   `AppDbContext.SaveChangesAsync`. Registrar `Scoped` em [Program.cs](backend/Program.cs#L25).
2. Remover **todos** os `SaveChangesAsync` de `SqlRepository` (Create/CreateBatch/Update/Delete/DeleteMany).
   Os repositórios passam a só manipular `DbSet`/`ChangeTracker`.
3. Hook de commit no `MediatorBus`: após `handler.HandleAsync` nas **duas** sobrecargas `SendAsync`
   (comandos), resolver `IUnitOfWork` **do mesmo scope** e chamar `CommitAsync`. `QueryAsync` **não** comita.
   Mover o tratamento de `DbUpdateConcurrencyException` para esse ponto único.
4. Reescrever `UpdateAsync` sem o `trackedEntry`: com commit único e entidade carregada+mutada no handler,
   o reattach é desnecessário. Manter apenas o caminho "detached → Attach + State=Modified".
5. Ajustar `UpdateShoppingItemCommandHandler` para **não** chamar `_dbContext.SaveChangesAsync` no meio
   ([ShoppingCommands.cs:163](backend/Features/Shopping/ShoppingCommands.cs#L163)).

**Resultado:** 420 testes passando (0 falhas). `SaveChangesAsync` removido de todos os métodos do `SqlRepository`. `MediatorBus.SendAsync` comita via `IUnitOfWork` após `HandleAsync`. `AuthController` injeta `IUnitOfWork` e chama `CommitAsync` nas mutações diretas de refresh token. Testes de integração atualizados com `await ctx.SaveChangesAsync()` após cada mutação. **Nota residual:** `UpdateShoppingItemCommandHandler` ainda usa `_dbContext` cru para queries em `IngredientesBases`/`Sinonimos`; remoção é escopo da Fase E.

---

## Fase B — Finalização de compras transacional (depende de A ✅) ✅ CONCLUÍDA (2026-06-18)

**Problema:** a regra "abastecer dispensa + limpar lista" roda no **frontend**, com `pantryApi.getAll()`
dentro de loop (N+1 de rede) e sem atomicidade ([ShoppingListPage.tsx:52-115,257](frontend/src/pages/ShoppingListPage.tsx#L52)).
`handleFinishShopping` e `handleFinishShoppingFromMode` são quase idênticos (duplicação).

**Passos:**
1. Backend: `FinishShoppingListCommand(string listName, IReadOnlyList<string> checkedIds)` + handler que,
   no mesmo UoW: para cada item marcado faz merge no `PantryItem` (somar quantidade / criar), depois remove
   todos os itens da lista. Publicar domain event de conclusão.
2. Endpoint `POST /shopping/finish` em [ShoppingController.cs](backend/Controllers/ShoppingController.cs).
3. Frontend: substituir as duas funções e `restockPantry` por **uma** chamada `shoppingApi.finish(...)`;
   eliminar a duplicação.

**Resultado:** `FinishShoppingListCommand` + `POST /shopping/finish` + `shoppingApi.finish()`. `handleFinishShopping` e `handleFinishShoppingFromMode` unificadas. `restockPantry` removida (eliminado double-restock em `handleToggleCheck`). 420 testes passando.

**Aceite:** finalização = 1 request, atômica; dispensa não fica em estado parcial se a rede cair. ✅

---

## Fase C — Primitivos de UI no frontend (paleta & tamanho) ✅ CONCLUÍDA (2026-06-18)

**Problema:** não existe componente `Button`/`Card`/`Chip`/`Input`. Há **620 `style={{}}` inline em 31 arquivos**
e **88 botões `className="btn"`** com override inline. O "Finalizar Compras" e os seletores de unidade/categoria
fogem do padrão por overrides ad-hoc, não por cor base.

**Passos:**
1. Criar `frontend/src/components/ui/`:
   - `Button.tsx` — props `variant: primary|secondary|ghost|danger|success` e `size: sm|md|lg`,
     mapeando as classes `.btn`/`.btn-*` já existentes ([index.css:456](frontend/src/index.css#L456)). Sem `style` no call-site.
   - `Card.tsx` (`.glass-card`), `Chip.tsx` (filtros de tag + categorias Hortifruti/Açougue…), `IconButton.tsx` (botão `✕`).
2. Migrar incrementalmente: **Shopping primeiro** (ShoppingChecklist/ShoppingListPage), depois Pantry, Diet,
   Recipes, Settings, Dashboard.
3. Padronizar os dois "Finalizar Compras" com `<Button variant="primary" size="lg">`, sem `boxShadow`/`borderRadius`/`padding` inline.

**Resultado:** `Button`, `Card`, `Chip`, `IconButton` criados em `frontend/src/components/ui/`. Classes `.btn-lg` e `.chip`/`.chip.selected` adicionadas ao `index.css`. Todos os `<button className="btn btn-*" style={{...}}>` migrados em 18 arquivos (Shopping, Pantry, Diet, Recipes, Settings, Dashboard). `<label className="btn btn-primary">` para inputs de arquivo mantidos como exceção justificada. 92 testes Jest passando.

**Aceite:** nenhuma cor hardcoded fora dos tokens CSS; um único conjunto de tamanhos de botão. ✅

---

## Fase D — Nomenclatura & limpeza backend ✅ CONCLUÍDA (2026-06-19)

**Problema:** termos legados de bancos antigos e PT/EN misturados.

**Passos:**
1. `document`/`documents` → `entity`/`entities` em [IRepository.cs](backend/Repositories/IRepository.cs) e
   [SqlRepository.cs](backend/Repositories/SqlRepository.cs) (renome de parâmetro, seguro).
2. Catálogo nutricional: namespace `Models.Sqlite` → `Models.Nutrition`; tipos PT→EN
   (`IngredienteBase`→`BaseIngredient`, `ProdutoComercial`→`CommercialProduct`, `Sinonimo`→`Synonym`,
   `Termo`→`Term`, `FrequenciaUso`→`UsageFrequency`, `UnidadePadrao`→`DefaultUnit`); DbSets em
   [AppDbContext.cs:15-17](backend/Repositories/AppDbContext.cs#L15); literal `Source = "LocalSqlite"`→`"LocalCatalog"`
   ([MacronutrientEngine.cs:40](backend/Services/Implementations/MacronutrientEngine.cs#L40)).
   **Gerar migration** (renomeia tabelas/colunas).
3. `using Microsoft.EntityFrameworkCore;` nos handlers; remover chamadas totalmente qualificadas
   ([ShoppingCommands.cs:145,154](backend/Features/Shopping/ShoppingCommands.cs#L145)).
4. `Console.WriteLine` → `ILogger`; parar de engolir exceção silenciosamente
   ([ShoppingCommands.cs:190](backend/Features/Shopping/ShoppingCommands.cs#L190)).

**Resultado:** Todos os tipos renomeados (namespace `Models.Nutrition` com `BaseIngredient`, `CommercialProduct`, `Synonym`). Parâmetros `document`→`entity` em IRepository/SqlRepository. Migration `20260619023922_RenameNutritionModels` usando `RenameTable`/`RenameColumn` (preserva dados). `ILogger` injetado em `UpdateShoppingItemCommandHandler` com `LogWarning` no catch. Fully-qualified `Microsoft.EntityFrameworkCore.*` removidos. `SystemLogsQueries` também atualizado. Teste de handler atualizado com `NullLogger`. **420 testes passando.**

**Aceite:** build + migration gerada com rename; suíte verde. ✅

---

## Fase E — Regra de negócio → domain event ✅ CONCLUÍDA (2026-06-19)

**Problema:** incremento de `FrequenciaUso` e `PurchaseHistory` estava embutido no Update genérico, com
`AppDbContext` injetado direto no handler.

**Resultado:** `ShoppingItemCheckedEvent` ganhou `ActiveProfileId`. Criado `ShoppingItemCheckedBusinessHandler` em `DomainEvents` com dois try/catch independentes (catalog + history). `UpdateShoppingItemCommandHandler` agora depende só de `IRepository<ShoppingItem>`, `IDomainEventDispatcher` e `IUserContext`. 405 unit tests passando (+8 novos).

**Aceite:** Update não acessa `AppDbContext` cru; regra coberta por 7 testes do event handler. ✅

---

## Fase F — Limpezas menores ✅ CONCLUÍDA (2026-06-19)

1. Remover `requestingUserId` das ~14 chamadas de [system-admin/src/services/api.ts](system-admin/src/services/api.ts)
   (backend autoriza por JWT em [LogsController.cs:58](backend/Controllers/LogsController.cs#L58); o param é peso morto).
2. CSS: remover o `@keyframes sync-pulse` duplicado ([index.css:1608 e 1675](frontend/src/index.css#L1675));
   consolidar `--accent-success`/`--accent-danger` com `--success`/`--danger`.
3. `Modal`: `center` e `vCenter` geram as mesmas classes ([Modal.tsx:26](frontend/src/components/Modal.tsx#L26)) — remover a redundante.
4. Tipar `fetchTableRows`/`fetchTables` (hoje `any`).

---

## Fase G — Internacionalização (i18next) 🟠

**Problema:** todas as strings de UI estão hardcoded em pt-BR, espalhadas em JSX, `alert()`/`showSnackbar()`,
`placeholder`, `title` e labels. Não há lib de i18n instalada. Para internacionalizar é preciso extrair as
strings para chaves e injetar valores via interpolação.

**Sinergia:** fazer **junto/depois da Fase C** — ao criar os primitivos de UI e migrar tela por tela, já se
trocam as strings literais por `t('chave')` na mesma passada (menos retrabalho).

### G.1 — Setup
1. Instalar `i18next`, `react-i18next`, `i18next-browser-languagedetector`.
   Para o idioma do dispositivo no APK: `@capacitor/device` (`Device.getLanguageCode()`).
2. Criar `frontend/src/i18n/index.ts` com `i18n.use(initReactI18next).init({ fallbackLng: 'pt-BR', supportedLngs: ['pt-BR','en'], interpolation:{ escapeValue:false }, ns:[...], defaultNS:'common' })`.
   Importar uma vez em [main.tsx](frontend/src/main.tsx).
3. Detecção/persistência: ler idioma salvo (Capacitor `Preferences` / `localStorage` chave `lang`),
   senão idioma do dispositivo, senão `pt-BR`.

### G.2 — Estrutura de arquivos (namespaces por módulo)
```
frontend/src/i18n/locales/
  pt-BR/{common,auth,shopping,pantry,diet,recipes,settings,dashboard}.json
  en/   {common,auth,shopping,pantry,diet,recipes,settings,dashboard}.json
```
- `common` = botões/ações genéricas, status, erros compartilhados.
- Demais namespaces espelham os módulos (e a ordem de migração da Fase C).

### G.3 — Convenção de chaves e variáveis
- Formato: `dot.case` hierárquico → `<área>.<contexto>.<item>`. Ex.:
  `shopping.checklist.finishButton`, `shopping.item.payLater`, `common.action.save`, `common.action.cancel`.
- **Interpolação** com `{{var}}`: `shopping.list.boughtCount` = `"{{checked}} de {{total}} comprados"` →
  `t('shopping.list.boughtCount', { checked, total })`.
- **Pluralização nativa** do i18next (sufixos `_one`/`_other`), substituindo as gambiarras atuais de
  `item${n!==1?'ns':''}` ([ShoppingChecklist.tsx:345](frontend/src/components/shopping/ShoppingChecklist.tsx#L345)):
  `shopping.exit.markedItems_one` = `"Você marcou {{count}} item como comprado."`,
  `shopping.exit.markedItems_other` = `"Você marcou {{count}} itens como comprados."` →
  `t('shopping.exit.markedItems', { count })`.
- **Datas/moeda** via `Intl` por locale: centralizar `formatCurrency`/`formatDate` em `i18n/format.ts` e
  remover os `R$ {price.toFixed(2).replace('.', ',')}` espalhados (ex.: [ShoppingChecklist.tsx:431](frontend/src/components/shopping/ShoppingChecklist.tsx#L431)).

### G.4 — Migração incremental
1. Trocar strings por `const { t } = useTranslation('<ns>')` tela a tela, na ordem da Fase C
   (Shopping → Pantry → Diet → Recipes → Settings → Dashboard → Auth).
2. Popular `pt-BR/*.json` com os textos atuais (verdade de origem) e `en/*.json` com a tradução.
3. Mensagens de `showMessage`/`showSnackbar` também viram chaves.

### G.5 — Troca de idioma (UI)
- Seletor em [SettingsPage.tsx](frontend/src/pages/SettingsPage.tsx) chamando `i18n.changeLanguage(lng)`
  e persistindo em `Preferences`.

### G.6 — Guarda contra regressão
- Adicionar `eslint-plugin-i18next` (regra `no-literal-string` no escopo `src/**`, com allowlist) para impedir
  novas strings hardcoded.

### Backend (follow-up, fora do escopo imediato)
As mensagens de erro/eventos vêm em pt-BR do backend (ex.: `NotFoundException("Receita não encontrada.")`).
Estratégia recomendada: backend passa a retornar **códigos** de erro estáveis (ex.: `recipe.notFound`) e o
frontend traduz; ou enviar `Accept-Language` e localizar no servidor. Decidir antes de traduzir mensagens de API.

### system-admin (separado)
É um app independente; se for internacionalizado, recebe sua **própria** instância de i18next com os mesmos
padrões — prioridade menor que o app principal.

**Aceite:** módulos migrados sem string hardcoded; alternância pt-BR↔en funcional e persistida; `fallbackLng`
em pt-BR; pluralização e moeda/data por locale.

---

## Observação arquitetural (avaliar, não obrigatório)

O `MediatorBus` cria um **scope de DI novo por comando** ([MediatorBus.cs:26,33](backend/Architecture/CQRS/MediatorBus.cs#L26)).
Isso isola o `DbContext` por comando — bom para o UoW por-comando da Fase A, mas impede que uma operação
abranja vários comandos numa só transação. A Fase B contorna isso colocando tudo num único comando.
Se no futuro precisar de transações multi-comando, reconsiderar esse `CreateScope()` por comando.
