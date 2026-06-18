# HomeSync — Plano de Ação para Testes Unitários

> Documento atualizado em 2026-06-18. Iterações 4, 5, 6, 7 e 8 concluídas.

---

## 📋 Visão Geral

Objetivo: Atingir **80%+ de cobertura** em código crítico (Auth, Permissions, IDOR, Queries/Commands).

**Stack de Testes:**
- **Backend:** xUnit + Moq + FluentAssertions
- **Frontend:** Jest + React Testing Library
- **Integração:** Testcontainers (PostgreSQL em container)
- **CI/CD:** GitHub Actions (executar testes em cada PR)

**Status atual:** 255 testes passando, 47 arquivos de teste, ~141 arquivos de produção.

---

## 🏗️ Estrutura de Pastas

### Backend (estrutura real)

```
backend/
└── Tests/
    ├── Features/
    │   ├── Auth/
    │   │   ├── Commands/
    │   │   │   ├── AuthenticateUserCommandHandlerTests.cs  ✅
    │   │   │   ├── CreateFamilyCommandHandlerTests.cs      ✅
    │   │   │   ├── CreateUserCommandHandlerTests.cs        ✅
    │   │   │   └── JoinFamilyCommandHandlerTests.cs        ✅
    │   │   ├── CreateProfileCommandHandlerTests.cs         ✅
    │   │   ├── GetAllProfilesQueryHandlerTests.cs          ✅
    │   │   └── GetProfileByIdQueryHandlerTests.cs          ✅
    │   ├── Diet/
    │   │   ├── Commands/
    │   │   │   └── UpsertDietLogCommandHandlerTests.cs    ✅
    │   │   └── Queries/
    │   │       └── GetDietLogByDateQueryHandlerTests.cs   ✅
    │   ├── MealPlan/ (pendente)
    │   ├── Pantry/
    │   │   ├── Commands/
    │   │   │   ├── CreatePantryItemCommandHandlerTests.cs         ✅
    │   │   │   ├── UpdatePantryItemCommandHandlerTests.cs         ✅
    │   │   │   ├── DeletePantryItemCommandHandlerTests.cs         ✅
    │   │   │   └── DeductPantryItemQuantityCommandHandlerTests.cs ✅
    │   │   └── Queries/
    │   │       ├── GetPantryItemByIdQueryHandlerTests.cs   ✅
    │   │       └── GetPantryItemsQueryHandlerTests.cs      ✅
    │   ├── Recipes/
    │   │   ├── Commands/
    │   │   │   ├── CreateRecipeCommandHandlerTests.cs  ✅
    │   │   │   ├── UpdateRecipeCommandHandlerTests.cs  ✅
    │   │   │   └── DeleteRecipeCommandHandlerTests.cs  ✅
    │   │   └── Queries/
    │   │       ├── GetAllRecipesQueryHandlerTests.cs       ✅
    │   │       └── GetRecipeByIdQueryHandlerTests.cs       ✅
    │   └── Shopping/
    │       ├── Commands/
    │       │   ├── CreateShoppingItemCommandHandlerTests.cs           ✅
    │       │   ├── DeleteShoppingItemCommandHandlerTests.cs           ✅
    │       │   └── ClearCompletedShoppingItemsCommandHandlerTests.cs ✅
    │       └── Queries/
    │           ├── GetShoppingItemByIdQueryHandlerTests.cs ✅
    │           └── GetShoppingItemsQueryHandlerTests.cs    ✅
    ├── Commands/
    │   └── CookRecipeCommandHandlerTests.cs    ✅
    ├── Services/
    │   ├── PasswordHasherTests.cs   ✅
    │   ├── TokenServiceTests.cs     ✅
    │   └── UserContextTests.cs      ✅
    ├── Validators/
    │   ├── CreateFamilyRequestValidatorTests.cs  ✅
    │   ├── JoinFamilyRequestValidatorTests.cs    ✅
    │   ├── LoginRequestValidatorTests.cs         ✅
    │   ├── PantryItemDtoValidatorTests.cs        ✅
    │   ├── RecipeDtoValidatorTests.cs            ✅
    │   ├── RegisterRequestValidatorTests.cs      ✅
    │   └── ShoppingItemDtoValidatorTests.cs      ✅
    ├── Middleware/ (pendente)
    └── Integration/ (pendente)
```

### Frontend

```
frontend/
├── src/
│   └── __tests__/
│       ├── pages/
│       │   ├── LoginPage.test.tsx      (pendente)
│       │   ├── SettingsPage.test.tsx   (pendente)
│       │   └── PantryPage.test.tsx     (pendente)
│       ├── components/
│       │   ├── LoginForm.test.tsx      (pendente)
│       │   └── ProfileSelector.test.tsx (pendente)
│       └── services/
│           ├── api.test.ts    (pendente)
│           └── logger.test.ts (pendente)
├── jest.config.js
├── jest.setup.ts
└── package.json
```

---

## 📐 Padrões de Nomenclatura

### Backend (xUnit)

**Padrão:** `[NomeDoHandler/Validador]Tests.cs`

```csharp
public class GetProfileByIdQueryHandlerTests
{
    [Fact]
    public async Task HandleAsync_WithValidOwnerId_ReturnsProfile() { }

    [Fact]
    public async Task HandleAsync_WithUnownedProfile_ThrowsForbiddenException() { }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public async Task HandleAsync_WithInvalidId_ReturnsNull(string invalidId) { }
}
```

### Frontend (Jest)

```typescript
describe('LoginForm', () => {
  it('should render email and password inputs', () => { });
  it('should validate email format before submit', async () => { });
  it('should call onSubmit with credentials when form is valid', async () => { });
});
```

---

## 🎯 Mapa de Cobertura por Feature

### 🔴 CRÍTICO — Ownership & IDOR (Alvo: 100%)

| Handler | Status |
|---|---|
| `GetProfileByIdQueryHandler` — validar OwnerId | ✅ feito |
| `GetAllProfilesQueryHandler` — filtrar por OwnerId | ✅ feito |
| `CreateProfileCommandHandler` — setar OwnerId | ✅ feito |
| `CreateFamilyCommandHandler` — validar criador é do JWT | ✅ feito |
| `JoinFamilyCommandHandler` — validar usuário é do JWT | ✅ feito |
| `GetPantryItemByIdQueryHandler` — ProfileId == ActiveProfileId | ✅ feito |
| `GetRecipeByIdQueryHandler` — ProfileId == ActiveProfileId | ✅ feito |
| `GetShoppingItemByIdQueryHandler` — ProfileId == ActiveProfileId | ✅ feito |
| `GetPantryItemsQueryHandler` — filtrar por perfil | ✅ feito |
| `GetShoppingItemsQueryHandler` — filtrar por perfil | ✅ feito |
| `GetAllRecipesQueryHandler` — filtrar por perfil | ✅ feito |
| `PermissionMiddleware.InvokeAsync` — validar X-Active-Profile-Id | ⬜ pendente |
| `TabAuthorizationHandler` — validar permissões de aba | ⬜ pendente |

### 🔴 CRÍTICO — Auth & Segurança (Alvo: 100%)

| Handler / Serviço | Status |
|---|---|
| `TokenService` — geração/validação JWT | ✅ feito |
| `PasswordHasher` — hash/verify PBKDF2 | ✅ feito |
| `UserContext` — extração de claims do JWT | ✅ feito |
| `AuthenticateUserCommandHandler` — login | ✅ feito |
| `CreateUserCommandHandler` — registro | ✅ feito |
| `ForgotPasswordCommandHandler` — reset flow | ⬜ pendente |
| `ResetPasswordCommandHandler` — reset flow | ⬜ pendente |
| `SetupTwoFactorCommandHandler` — setup 2FA | ⬜ pendente |
| `ConfirmTwoFactorCommandHandler` — confirmar 2FA | ⬜ pendente |
| `VerifyTotpCommandHandler` — verificar TOTP | ⬜ pendente |
| `LoginRequestValidator` | ✅ feito |
| `RegisterRequestValidator` | ✅ feito |
| `CreateFamilyRequestValidator` | ✅ feito |
| `JoinFamilyRequestValidator` | ✅ feito |

### 🟡 ALTO — Commands Principais (Alvo: 80%+)

| Handler | Status |
|---|---|
| `CookRecipeCommandHandler` — deduzir ingredientes da dispensa | ✅ feito |
| `DeductPantryItemQuantityCommandHandler` — deduzir estoque | ✅ feito |
| `CreatePantryItemCommandHandler` | ✅ feito |
| `UpdatePantryItemCommandHandler` | ✅ feito |
| `DeletePantryItemCommandHandler` | ✅ feito |
| `CreateRecipeCommandHandler` | ✅ feito |
| `UpdateRecipeCommandHandler` | ✅ feito |
| `DeleteRecipeCommandHandler` | ✅ feito |
| `CreateShoppingItemCommandHandler` | ✅ feito |
| `UpdateShoppingItemCommandHandler` | ⬜ pendente |
| `DeleteShoppingItemCommandHandler` | ✅ feito |
| `CreateShoppingItemsBatchCommandHandler` | ⬜ pendente |
| `ClearCompletedShoppingItemsCommandHandler` | ✅ feito |
| `UpsertDietLogCommandHandler` — validar macros | ✅ feito |
| `AddDietLogEntryCommandHandler` | ⬜ pendente |
| `DeleteDietLogCommandHandler` | ⬜ pendente |
| `UpsertMealPlanCommandHandler` | ⬜ pendente |
| `GenerateWeeklyMealPlanCommandHandler` | ⬜ pendente |
| `DeleteMealPlanCommandHandler` | ⬜ pendente |

### 🟡 ALTO — Queries Principais (Alvo: 80%+)

| Handler | Status |
|---|---|
| `GetDietLogByDateQueryHandler` — cálculo de macros | ✅ feito |
| `GetDietLogsByRangeQueryHandler` | ✅ feito |
| `GetMealPlanByWeekQueryHandler` | ⬜ pendente |
| `GenerateMealPlanShoppingListQueryHandler` | ⬜ pendente |
| `GetRecipesByAvailableIngredientsQueryHandler` — match com dispensa | ⬜ pendente |
| `SearchRecipesQueryHandler` | ⬜ pendente |
| `GetExpiringPantryItemsQueryHandler` | ⬜ pendente |
| `GetShoppingExpensesQueryHandler` | ⬜ pendente |
| `GetLastShoppingItemPriceQueryHandler` | ⬜ pendente |
| `GetFamilyMembersQueryHandler` | ⬜ pendente |
| `GetFamilyByCodeQueryHandler` | ⬜ pendente |

### 🟡 ALTO — Validators FluentValidation (Alvo: 100%)

| Validator | Status |
|---|---|
| `LoginRequestValidator` | ✅ feito |
| `RegisterRequestValidator` | ✅ feito |
| `CreateFamilyRequestValidator` | ✅ feito |
| `JoinFamilyRequestValidator` | ✅ feito |
| `PantryItemDtoValidator` | ✅ feito |
| `RecipeDtoValidator` | ✅ feito |
| `ShoppingItemDtoValidator` | ✅ feito |
| `DietLogDtoValidator` | ✅ feito |
| `MealPlanDtoValidator` | ✅ feito |
| `UserProfileDtoValidator` | ✅ feito |
| `ForgotPasswordRequestValidator` | ✅ feito |

### 🟢 MÉDIO — Serviços e Lógica Pura (Alvo: 50%+)

| Componente | Status |
|---|---|
| `MacronutrientEngine` — cálculo de macros | ⬜ pendente |
| `UnitConverterService` — conversão de unidades | ✅ feito |
| `OcrSanitizerService` — sanitização de OCR | ⬜ pendente |
| `MediatorBus` — dispatch commands/queries | ⬜ pendente |
| `MappingProfile` — AutoMapper (amostragem) | ⬜ pendente |
| `DomainEventDispatcher` — dispatch de eventos | ⬜ pendente |
| `RecipeCookedEventHandler` — evento de receita cozinhada | ⬜ pendente |

### 🟢 MÉDIO — Handlers de Menor Prioridade

| Handler | Módulo |
|---|---|
| `GetSmartShoppingSuggestionsQueryHandler` | Shopping |
| `GetShoppingSuggestionsQueryHandler` | Shopping |
| `GetMonthlyExpensesQueryHandler` | Shopping |
| `UpdateMemberRoleCommandHandler` | Auth/Family |
| `HandleFamilyAdminTransferCommandHandler` | Auth/Family |
| `DeleteProfileCommandHandler` | Auth |
| `UpdateProfileCommandHandler` | Auth |
| `DeleteUserAccountCommandHandler` | Auth |
| `LogClientErrorCommandHandler` | SystemLogs |
| `LogExceptionCommandHandler` | SystemLogs |

### ⚪ BAIXO — Não prioritários

- Controllers (cobertos por testes de integração)
- SystemLogs GitHub handlers (integração externa)
- `SmtpEmailService` (side-effect externo)
- `GeminiService` (AI externa)
- `SyncHub` (SignalR — requer integração)
- `SeedController`

---

## 📈 Roadmap de Implementação

### **Iteração 1** — Fundação ✅ (2026-06-17)
- ✅ Criar projeto xUnit (`backend/Tests`)
- ✅ Configurar Jest no frontend
- ✅ Criar primeiros testes de Auth crítico
- **Total:** 44 testes passando

### **Iterações 2–3** — Cobertura Crítica ✅ (2026-06-17)
- ✅ Ownership: GetPantryItemById, GetRecipeById, GetShoppingItemById
- ✅ Commands: CreatePantryItem, CreateRecipe
- ✅ Validators: Login, Register, CreateFamily, JoinFamily
- ✅ Services: TokenService (8 testes), PasswordHasher (9 testes)
- **Total:** 96 testes passando, 0 falhas

### **Iteração 4** — Validators de Domínio ✅ (2026-06-18)
- ✅ `PantryItemDtoValidator` — Name, Quantity ≥ 0, Unit, Price opcional
- ✅ `ShoppingItemDtoValidator` — Name, Quantity > 0 (regra diferente do Pantry!), Unit, Price opcional
- ✅ `RecipeDtoValidator` — Title (max 150), PrepTime > 0, Servings > 0, Ingredients não vazio
- **Total:** 135 testes passando (+39 testes)

### **Iteração 5** — Queries de Listagem + Auth Security ✅ (2026-06-18)
- ✅ `GetProfileByIdQueryHandler` — retorna/null
- ✅ `GetPantryItemsQueryHandler` — ordenação por Name, spec por perfil
- ✅ `GetShoppingItemsQueryHandler` — não marcados primeiro, desc por CreatedAt
- ✅ `GetAllRecipesQueryHandler` — filtra por perfil, desc por CreatedAt
- ✅ `UserContext` — claims JWT, fallback FamilyId→UserId, X-Active-Profile-Id header
- ✅ `AuthenticateUserCommandHandler` — email inválido, senha errada, sucesso, promoção super admin
- ✅ `CreateUserCommandHandler` — normaliza email, seta CreatedAt
- **Total:** 162 testes passando (+27 testes)

### **Iteração 6** — Commands e Queries Centrais ✅ (2026-06-18)
- ✅ `CookRecipeCommandHandler` — multiplier, log, evento RecipeCookedEvent
- ✅ `DeductPantryItemQuantityCommandHandler` — retry loop até 5x + ConflictException
- ✅ `UpdatePantryItemCommandHandler`, `DeletePantryItemCommandHandler`
- ✅ `CreateShoppingItemCommandHandler` — verifica domain event, FamilyId no evento
- ✅ `DeleteShoppingItemCommandHandler`, `ClearCompletedShoppingItemsCommandHandler`
- ✅ `UpdateRecipeCommandHandler` — RecalculateMacros, `DeleteRecipeCommandHandler`
- ✅ `UpsertDietLogCommandHandler` — upsert logic, normalização de data
- ✅ `GetDietLogByDateQueryHandler` — retorno, null, FindOneAsync chamado
- **Total:** 200 testes passando (+38 testes)

### **Iteração 7** — Validators Restantes + Serviços Puros ✅ (2026-06-18)
- ✅ `DietLogDtoValidator` — Date obrigatória, metas opcionais ≥ 0
- ✅ `MealPlanDtoValidator` — WeekStartDate obrigatória
- ✅ `UserProfileDtoValidator` — Name obrigatório, max 50 chars
- ✅ `ForgotPasswordRequestValidator` — Email obrigatório e formato válido
- ✅ `GetDietLogsByRangeQueryHandler` — ordenação, lista vazia, FindAsync 1x
- ✅ `UnitConverterService` — g↔kg, ml↔L, xícara/colher↔g com densidade
- **Total:** 239 testes passando (+39 testes)

### **Iteração 8** — Integração com Testcontainers ✅ (2026-06-18)
- ✅ `IntegrationTestFixture` — container PostgreSQL compartilhado por collection (xUnit `ICollectionFixture`)
- ✅ `AuthIntegrationTests` — Register → Login → CreateFamily E2E (5 testes) contra banco real
- ✅ `PantryIntegrationTests` — CRUD + JSON column MacrosPer100 (6 testes) contra banco real
- ✅ `RecipeIntegrationTests` — CRUD + JSON columns (Ingredients/Tags/Steps/Macros) (5 testes)
- **Total:** 255 testes passando (+16 testes)

### **Iteração 9** — Frontend Jest
- ⬜ `LoginPage`, `SettingsPage`, `PantryPage`
- ⬜ `LoginForm`, `ProfileSelector`
- ⬜ `api.test.ts`, `logger.test.ts`
- Meta: 70%+ cobertura frontend

---

## 📊 Estado Real da Cobertura (2026-06-18)

| Camada | Handlers/Arquivos | Cobertos | % Atual | Alvo |
|---|---|---|---|---|
| **Handlers (Commands)** | ~50 | 7 | 14% | 70% |
| **Handlers (Queries)** | ~32 | 8 | 25% | 70% |
| **Validators** | 11 | 7 | 64% | 100% |
| **Services** | 6 | 3 | 50% | 80% |
| **Middleware** | 2 | 0 | 0% | 100% |
| **Controllers** | 8 | 0 | 0% | cobertura por integração |
| **Frontend** | ~50 componentes | 0 | 0% | 70% |

**Principal causa da baixa cobertura:** dos 82 handlers existentes, apenas 9 têm testes. Módulos inteiros (Diet, MealPlan, TwoFactor, SystemLogs, Shopping commands) têm **zero** cobertura.

---

## 🧪 Templates de Testes

### Backend — xUnit Query com Ownership

```csharp
using Xunit;
using Moq;
using FluentAssertions;
using HomeSync.Api.Features.Auth;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services.Interfaces;

public class GetProfileByIdQueryHandlerTests
{
    private readonly Mock<IRepository<UserProfile>> _mockRepository = new();
    private readonly Mock<IUserContext> _mockUserContext = new();
    private readonly GetProfileByIdQueryHandler _sut;

    public GetProfileByIdQueryHandlerTests()
    {
        _sut = new GetProfileByIdQueryHandler(_mockRepository.Object, _mockUserContext.Object);
    }

    [Fact]
    public async Task HandleAsync_WithValidOwnedProfile_ReturnsProfile()
    {
        var profileId = Guid.NewGuid().ToString();
        var userId = Guid.NewGuid().ToString();
        var profile = new UserProfile { Id = profileId, OwnerId = userId, Name = "Perfil Teste" };

        _mockUserContext.Setup(x => x.UserId).Returns(userId);
        _mockRepository.Setup(x => x.GetByIdAsync(profileId)).ReturnsAsync(profile);

        var result = await _sut.HandleAsync(new GetProfileByIdQuery { Id = profileId });

        result.Should().NotBeNull();
        result!.Name.Should().Be("Perfil Teste");
    }

    [Fact]
    public async Task HandleAsync_WithUnownedProfile_ThrowsForbiddenException()
    {
        var profileId = Guid.NewGuid().ToString();
        var profile = new UserProfile { Id = profileId, OwnerId = "outro-user" };

        _mockUserContext.Setup(x => x.UserId).Returns("meu-user");
        _mockRepository.Setup(x => x.GetByIdAsync(profileId)).ReturnsAsync(profile);

        await Assert.ThrowsAsync<Exceptions.ForbiddenException>(
            () => _sut.HandleAsync(new GetProfileByIdQuery { Id = profileId })
        );
    }
}
```

### Backend — xUnit Validator

```csharp
public class PantryItemDtoValidatorTests
{
    private readonly PantryItemDtoValidator _validator = new();

    [Fact]
    public async Task Validate_WithValidItem_ShouldPass()
    {
        var request = new PantryItemDto { Name = "Arroz", Quantity = 1000, Unit = "g" };
        var result = await _validator.ValidateAsync(request);
        result.IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public async Task Validate_WithEmptyName_ShouldFail(string name)
    {
        var request = new PantryItemDto { Name = name, Quantity = 1000, Unit = "g" };
        var result = await _validator.ValidateAsync(request);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Name");
    }
}
```

### Backend — xUnit Integration Test com Testcontainers

```csharp
public class PantryIntegrationTests : IAsyncLifetime
{
    private PostgreSqlContainer _container;
    private IRepository<PantryItem> _repository;
    private AppDbContext _dbContext;

    public async Task InitializeAsync()
    {
        _container = new PostgreSqlBuilder()
            .WithDatabase("testdb").WithUsername("test").WithPassword("test").Build();
        await _container.StartAsync();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(_container.GetConnectionString()).Options;

        _dbContext = new AppDbContext(options);
        await _dbContext.Database.EnsureCreatedAsync();
        _repository = new SqlRepository<PantryItem>(_dbContext);
    }

    [Fact]
    public async Task CreateAsync_WithValidItem_ShouldPersist()
    {
        var item = new PantryItem { Name = "Arroz", Quantity = 1000, Unit = "g", ProfileId = "profile-123" };
        await _repository.CreateAsync(item);
        var saved = await _repository.GetByIdAsync(item.Id);
        Assert.NotNull(saved);
        Assert.Equal("Arroz", saved.Name);
    }

    public async Task DisposeAsync() => await _container.DisposeAsync();
}
```

### Frontend — Jest Component Test

```typescript
import { render, screen, fireEvent, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { LoginForm } from '../LoginForm';

describe('LoginForm', () => {
  it('should render email and password inputs', () => {
    render(<LoginForm />);
    expect(screen.getByLabelText(/email/i)).toBeInTheDocument();
    expect(screen.getByLabelText(/password/i)).toBeInTheDocument();
  });

  it('should call onSubmit with credentials when valid', async () => {
    const user = userEvent.setup();
    const mockOnSubmit = jest.fn();
    render(<LoginForm onSubmit={mockOnSubmit} />);

    await user.type(screen.getByLabelText(/email/i), 'user@example.com');
    await user.type(screen.getByLabelText(/password/i), 'password123');
    await user.click(screen.getByRole('button', { name: /login/i }));

    await waitFor(() => {
      expect(mockOnSubmit).toHaveBeenCalledWith({
        email: 'user@example.com',
        password: 'password123'
      });
    });
  });
});
```

---

## ⚙️ Configuração

### Backend — Projeto xUnit (já criado)

```bash
cd backend/Tests
dotnet test                                                         # rodar testes
dotnet test /p:CollectCoverage=true /p:CoverageFormat=opencover    # com cobertura
```

### Frontend — Configurar Jest

```bash
cd frontend
npm install --save-dev jest @testing-library/react @testing-library/jest-dom jest-environment-jsdom @babel/preset-typescript
npm run test:coverage
```

---

## 🔄 CI/CD — GitHub Actions

```yaml
# .github/workflows/tests.yml
name: Tests
on: [push, pull_request]

jobs:
  backend-tests:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v3
      - uses: actions/setup-dotnet@v3
        with:
          dotnet-version: '10.0.x'
      - run: cd backend/Tests && dotnet test --verbosity normal

  frontend-tests:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v3
      - uses: actions/setup-node@v3
        with:
          node-version: '20'
      - run: cd frontend && npm ci && npm run test:coverage
```

---

## 📌 Próximas Ações Priorizadas

1. **Iteração 6** — Commands de negócio: CookRecipe, DeductPantry (retry loop), Shopping CRUD, `GetMonthlyExpensesQueryHandler`
2. **Iteração 7** — 4 validators faltantes + `MacronutrientEngine` + `UnitConverterService`
4. **Iteração 8** — Testes de integração com Testcontainers (PostgreSQL real)
5. **Iteração 9** — Frontend Jest (LoginPage, SettingsPage, PantryPage)

---

## 🎓 Recursos Úteis

| Recurso | Link |
|---|---|
| xUnit Documentation | https://xunit.net/docs/getting-started |
| Moq Documentation | https://github.com/moq/moq4/wiki/Quickstart |
| FluentAssertions | https://fluentassertions.com/ |
| Jest Documentation | https://jestjs.io/docs/getting-started |
| React Testing Library | https://testing-library.com/docs/react-testing-library/intro/ |
| Testcontainers .NET | https://testcontainers.com/modules/testcontainers-dotnet/ |
