# Refactor Plan - HomeSync

Tabela de acompanhamento das melhorias e correções no ecossistema do HomeSync.

---

## 📋 Lista de Tarefas

### Passo 1: Infraestrutura e Segurança
- [x] Configurar portas do Postgres para escutar estritamente em `127.0.0.1:5432:5432` no `docker-compose.yml`
- [x] Adicionar `healthcheck` no Postgres e marcar o backend para esperar por `condition: service_healthy` no `docker-compose.yml`
- [x] Lançar `InvalidOperationException` se `Jwt:Secret` estiver ausente no `DependencyInjectionExtensions.cs`
- [x] Restringir `dbContext.Database.MigrateAsync()` em `Program.cs` para rodar exclusivamente em `Development`

### Passo 2: Clean Architecture no Backend
- [x] Mover interfaces de repositórios para `backend/Repositories/Interfaces/` e implementações para `backend/Repositories/Implementations/`
- [x] Mover interfaces de serviços para `backend/Services/Interfaces/` e implementações para `backend/Services/Implementations/`
- [x] Corrigir referências de namespaces e injeção de dependência em todo o backend

### Passo 3: Ordenação de Dados no Banco e Retry CQRS
- [x] Adicionar propriedades de ordenação em `ISpecification.cs` e `BaseSpecification.cs`
- [x] Implementar as cláusulas `OrderBy` / `OrderByDescending` no compilador do `SqlRepository.cs`
- [x] Migrar ordenações in-memory de `PantryQueries.cs`, `DietQueries.cs` e `RecipeQueries.cs` para ordenações SQL nativas via Specification
- [x] Otimizar a reflexão de varredura CQRS de DI em `DependencyInjectionExtensions.cs`
- [x] Refatorar e simplificar a resiliência concorrente de dedução em `PantryCommands.cs`

### Passo 4: Paginação no Backend e Bulk Resolver
- [x] Criar DTO `PagedResult.cs`
- [x] Adicionar paginação e limite de 12 itens por página em `RecipeQueries.cs`
- [x] Inserir resolvedor em lote (*Bulk Resolver*) para dados aninhados no Database Manager em `SystemLogsQueries.cs`

### Passo 5: Paginação e Cache no Frontend
- [x] Criar hooks customizados `useOfflineSync.ts`, `useHeartbeat.ts` e `usePermissionWatcher.ts`
- [x] Limpar o `App.tsx` global consumindo os novos hooks customizados
- [x] Implementar paginação local em memória no `offlineInterceptor.ts` para modo offline

### Passo 6: Modais, Performance e Estilização no Frontend
- [ ] Criar o CSS Module `UsersPage.module.css` e remover estilos inline em `UsersPage.tsx`
- [ ] Aplicar `useDeferredValue` para a busca de usuários e `AbortController` para as chamadas de rede em `UsersPage.tsx`
- [ ] Criar formulário administrativo composto `UserForm.tsx`, `EditUserModal.tsx` e `DeleteUserModal.tsx` com confirmação e cascata
- [ ] Sincronizar o estado do tema de forma puramente declarativa em `Layout.tsx`

### Passo 7: Testes e QA
- [ ] Adicionar testes de unidade fornecendo tokens cancelados para os handlers em `backend/Tests`
- [ ] Dividir fisicamente os testes em `HomeSync.Api.UnitTests.csproj` e `HomeSync.Api.IntegrationTests.csproj`
- [ ] Validar a execução completa da suíte de testes (`dotnet test`)
- [ ] Executar `git add`, `git commit` e `git push`
