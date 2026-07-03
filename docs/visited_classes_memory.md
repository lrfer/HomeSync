# Memória de Classes Visitadas (Comitê - Rodada 12)

Esta memória consolida os arquivos inspecionados durante a varredura profunda de concorrência e lifecycle.

## Backend (C# / .NET)

### CQRS & Persistência (Foco Principal da Auditoria de Concorrência)
- `EfUnitOfWork.cs` 🔴 (Bug de `DbUpdateConcurrencyException` silenciado em transações explícitas)
- `AppDbContext.cs` 🟢 (EF Core mappings e DbSet)

### Serviços e Providers
- `MacronutrientEngine.cs` 🟢 (Auditado via histórico e varreduras prévias)
- `OpenFoodFactsProvider.cs` 🟢 (Tratamento de exceções e timeout validados)
- `GlobalCatalogProvider.cs` 🟢 (Catch de exceções genéricas analisado)
- `UnitConverterService.cs` 🟢 (Catch de exceções e processamento síncrono)
- `GeminiService.cs` 🟢 (Timeout e CancellationToken validados)

### Event Handlers (CQRS)
- `ShoppingItemCheckedBusinessHandler.cs` 🟢
- `ShoppingEventsHandler.cs` 🟢
- `RecipeCookedEventHandler.cs` 🟢

### Testes de Integração
- `CqrsPipelineIntegrationTests.cs` 🔴 (Lacuna de teste: simulação de violação de concorrência dentro de transação)
- `ConcurrencyIntegrationTests.cs` 🟢 (Task.WhenAll isolado e assertivas de concorrência funcionando)
- `ShoppingIntegrationTests.cs` 🟢
- `RecipeIntegrationTests.cs` 🟢
- `PantryIntegrationTests.cs` 🟢

### Arquitetura Base
- `WebApplicationExtensions.cs` 🟢 (Distributed Locks com Redis para inicialização/Postgres em `MigrateAsync`)
- `DependencyInjectionExtensions.cs` 🟢
- `DomainEventDispatcher.cs` 🟢
- `GlobalExceptionMiddleware.cs` 🟢 (Tratamento global e ConflictException)

## Frontend (React) - App Principal

### Hooks Customizados
- `useRecipeTimer.ts` 🔴 (Vazamento de `setTimeout` dentro de `setInterval` não tratado no teardown)
- `useDebounce.ts` 🟢 (Timer limpo no ciclo de vida)

### Contextos (Context API)
- `SnackbarContext.tsx` 🟡 (Timeouts de 4000ms criam lixo na memória se não cancelados manualmente via `clearTimeout`)

### Serviços e Utils
- `logger.ts` 🟢 (Timeouts utilizados nos testes e mockados de forma segura)

### Componentes de UI
- `AutocompleteInput.tsx` 🟢 (Limpeza de ref garantida via `window.setTimeout`)

## System Admin (React)
- Nenhum componente do `system-admin` apresentou `setTimeout`, `setInterval` não finalizados ou laços desprotegidos. A arquitetura compartilhada através do pacote auth demonstrou estabilidade herdada do App Principal.

# Memória de Classes Visitadas (Comitê - Rodada 13 - Performance e Code Smells)

## Backend (C# / .NET)
- `ShoppingController.cs` 🔴 (Uso excessivo de exceptions para fluxo, vazamento de materialização LINQ, consumo inseguro de MemoryStream no OCR)

## Frontend (React) - App Principal
- `ShoppingListPage.tsx` 🔴 (Tipagem dinâmica `any` no catch, falta de `React.memo`, lógicas de optimistic UI acopladas)
- `offlineSync.ts` 🟡 (Assinaturas e vetores fracamente tipados usando `any`)
- `offlineSync.test.ts` & `core.test.ts` 🔴 (Falsos positivos em testes devidos a mocks tipados livremente com `any`)
