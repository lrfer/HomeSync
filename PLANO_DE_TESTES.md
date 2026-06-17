# HomeSync — Plano de Ação para Testes Unitários

> Documento gerado em 2026-06-17. Descreve estratégia, estrutura e templates para testes no HomeSync.

---

## 📋 Visão Geral

Objetivo: Atingir **80%+ de cobertura** em código crítico (Auth, Permissions, IDOR, Queries/Commands).

**Stack de Testes:**
- **Backend:** xUnit + Moq + FluentAssertions
- **Frontend:** Jest + React Testing Library
- **Integração:** Testcontainers (PostgreSQL em container para testes)
- **CI/CD:** GitHub Actions (executar testes em cada PR)

---

## 🏗️ Estrutura de Pastas

### Backend

```
backend/
├── Tests/
│   ├── Unit/
│   │   ├── Features/
│   │   │   ├── Auth/
│   │   │   │   ├── Queries/
│   │   │   │   │   ├── GetAllProfilesQueryHandlerTests.cs
│   │   │   │   │   ├── GetUserByIdQueryHandlerTests.cs
│   │   │   │   │   └── GetProfileByIdQueryHandlerTests.cs
│   │   │   │   └── Commands/
│   │   │   │       ├── CreateProfileCommandHandlerTests.cs
│   │   │   │       ├── CreateFamilyCommandHandlerTests.cs
│   │   │   │       └── JoinFamilyCommandHandlerTests.cs
│   │   │   ├── Pantry/
│   │   │   │   ├── Queries/
│   │   │   │   │   └── GetPantryItemByIdQueryHandlerTests.cs
│   │   │   │   └── Commands/
│   │   │   │       ├── CreatePantryItemCommandHandlerTests.cs
│   │   │   │       └── DeductPantryItemCommandHandlerTests.cs
│   │   │   ├── Recipes/
│   │   │   │   ├── Queries/
│   │   │   │   │   └── GetRecipeByIdQueryHandlerTests.cs
│   │   │   │   └── Commands/
│   │   │   │       ├── CreateRecipeCommandHandlerTests.cs
│   │   │   │       └── CookRecipeCommandHandlerTests.cs
│   │   │   ├── Shopping/
│   │   │   │   └── Queries/
│   │   │   │       └── GetShoppingItemByIdQueryHandlerTests.cs
│   │   │   └── Diet/
│   │   │       └── Queries/
│   │   │           └── GetDietLogByDateQueryHandlerTests.cs
│   │   ├── Validators/
│   │   │   ├── LoginRequestValidatorTests.cs
│   │   │   ├── RegisterRequestValidatorTests.cs
│   │   │   └── CreateFamilyRequestValidatorTests.cs
│   │   ├── Middleware/
│   │   │   └── PermissionMiddlewareTests.cs
│   │   └── Services/
│   │       ├── TokenServiceTests.cs
│   │       ├── PasswordHasherTests.cs
│   │       └── UserContextTests.cs
│   └── Integration/
│       ├── Auth/
│       │   ├── LoginIntegrationTests.cs
│       │   └── CreateFamilyIntegrationTests.cs
│       ├── Pantry/
│       │   └── PantryIntegrationTests.cs
│       └── Recipes/
│           └── RecipeIntegrationTests.cs
```

### Frontend

```
frontend/
├── src/
│   ├── __tests__/
│   │   ├── pages/
│   │   │   ├── LoginPage.test.tsx
│   │   │   ├── SettingsPage.test.tsx
│   │   │   └── PantryPage.test.tsx
│   │   ├── components/
│   │   │   ├── LoginForm.test.tsx
│   │   │   └── ProfileSelector.test.tsx
│   │   └── services/
│   │       ├── api.test.ts
│   │       └── logger.test.ts
│   └── (resto do código)
├── jest.config.js
├── jest.setup.ts
└── package.json
```

---

## 📐 Padrões de Nomenclatura

### Backend (xUnit)

**Padrão:** `[NomeDoHandler/Validador]Tests.cs`

```csharp
// Nome do arquivo: GetProfileByIdQueryHandlerTests.cs
// Estrutura: Arrange → Act → Assert (AAA)

public class GetProfileByIdQueryHandlerTests
{
    [Fact]
    public async Task HandleAsync_WithValidOwnerId_ReturnsProfile()
    {
        // Arrange
        var handler = new GetProfileByIdQueryHandler(mockRepository, mockUserContext);
        
        // Act
        var result = await handler.HandleAsync(query);
        
        // Assert
        Assert.NotNull(result);
    }

    [Fact]
    public async Task HandleAsync_WithUnownedProfile_ThrowsForbiddenException()
    {
        // Teste de ownership
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public async Task HandleAsync_WithInvalidId_ReturnsNull(string invalidId)
    {
        // Teste parametrizado
    }
}
```

### Frontend (Jest)

**Padrão:** `[NomeDoComponente].test.tsx`

```typescript
// Nome: LoginForm.test.tsx
describe('LoginForm', () => {
  it('should render email and password inputs', () => {
    // Arrange
    // Act
    // Assert
  });

  it('should validate email format before submit', async () => {
    // Teste de validação
  });

  it('should call onSubmit with credentials when form is valid', async () => {
    // Teste de callback
  });
});
```

---

## 🎯 Mapa de Cobertura por Feature

### 🔴 CRÍTICO (Alvo: 100% cobertura)

#### Auth — Ownership & IDOR
- ✅ `GetProfileByIdQueryHandler` — validar `OwnerId` match
- ✅ `CreateProfileCommandHandler` — garantir `OwnerId` é setado
- ✅ `GetAllProfilesQuery` — filtrar por `OwnerId`
- ✅ `CreateFamilyCommand` — validar criador é do JWT
- ✅ `JoinFamilyCommand` — validar usuário é do JWT
- ✅ `LoginRequest` + `RegisterRequest` Validators
- ✅ `PermissionMiddleware.InvokeAsync` — validação de `X-Active-Profile-Id`

#### Pantry / Recipes / Shopping — GetById com Ownership
- ✅ `GetPantryItemByIdQueryHandler` — `ProfileId == ActiveProfileId`
- ✅ `GetRecipeByIdQueryHandler` — `ProfileId == ActiveProfileId`
- ✅ `GetShoppingItemByIdQueryHandler` — `ProfileId == ActiveProfileId`

#### Security Services
- ✅ `TokenService` — geração/validação de JWT
- ✅ `PasswordHasher` — hash/verify com PBKDF2
- ✅ `UserContext` — extração de claims do JWT

---

### 🟡 ALTO (Alvo: 80%+ cobertura)

#### Validators (FluentValidation)
- ✅ `LoginRequestValidator`
- ✅ `RegisterRequestValidator`
- ✅ `CreateFamilyRequestValidator`
- ✅ `JoinFamilyRequestValidator`
- ✅ `CreatePantryItemDtoValidator`
- ✅ `CreateRecipeValidator`

#### Commands Principais
- ✅ `CreatePantryItemCommand` → deduzir do shopping
- ✅ `CookRecipeCommand` → deduzir ingredientes
- ✅ `CreateRecipeCommand` → validar ingredientes
- ✅ `UpdateDietLogCommand` → validar macros

#### Queries Principais
- ✅ `GetPantryByProfileQuery` → filtrar por perfil
- ✅ `GetAvailableRecipesQuery` → match com dispensa
- ✅ `GetDietLogByDateQuery` → cálculo de macros

#### Frontend Pages & Components
- ✅ `LoginPage` — fluxo de login/erro
- ✅ `SettingsPage` — criar família/entrar em família
- ✅ `PantryPage` — listar/filtrar itens
- ✅ `RecipesPage` — busca e filtros

---

### 🟢 MÉDIO (Alvo: 50%+ cobertura)

#### Utilities & Helpers
- ✅ `MediatorBus` — dispatch de commands/queries
- ✅ `Repository<T>` — CRUD básico
- ✅ `AutoMapper` — mappings (amostragem)
- ✅ `Logger` — frontend logger

#### Frontend Components Menores
- ✅ `ProfileSelector`
- ✅ `ItemCard`
- ✅ `DatePicker`

---

## 🧪 Templates de Testes

### Backend — xUnit Query com Ownership

```csharp
using Xunit;
using Moq;
using FluentAssertions;
using HomeSync.Api.Features.Auth;
using HomeSync.Api.Models;
using HomeSync.Api.Services;
using HomeSync.Api.Repositories;

public class GetProfileByIdQueryHandlerTests
{
    private readonly Mock<IRepository<UserProfile>> _mockRepository;
    private readonly Mock<IUserContext> _mockUserContext;
    private readonly GetProfileByIdQueryHandler _handler;

    public GetProfileByIdQueryHandlerTests()
    {
        _mockRepository = new Mock<IRepository<UserProfile>>();
        _mockUserContext = new Mock<IUserContext>();
        _handler = new GetProfileByIdQueryHandler(_mockRepository.Object, _mockUserContext.Object);
    }

    [Fact]
    public async Task HandleAsync_WithValidOwnedProfile_ReturnsProfile()
    {
        // Arrange
        var profileId = Guid.NewGuid().ToString();
        var userId = Guid.NewGuid().ToString();
        var profile = new UserProfile 
        { 
            Id = profileId, 
            OwnerId = userId,
            Name = "Perfil Teste"
        };

        _mockUserContext.Setup(x => x.UserId).Returns(userId);
        _mockUserContext.Setup(x => x.FamilyId).Returns((string)null);
        _mockUserContext.Setup(x => x.ActiveProfileId).Returns(userId);
        _mockRepository.Setup(x => x.GetByIdAsync(profileId))
            .ReturnsAsync(profile);

        // Act
        var result = await _handler.HandleAsync(new GetProfileByIdQuery { Id = profileId });

        // Assert
        result.Should().NotBeNull();
        result.Id.Should().Be(profileId);
        result.Name.Should().Be("Perfil Teste");
    }

    [Fact]
    public async Task HandleAsync_WithUnownedProfile_ThrowsForbiddenException()
    {
        // Arrange
        var profileId = Guid.NewGuid().ToString();
        var userId = Guid.NewGuid().ToString();
        var otherUserId = Guid.NewGuid().ToString();
        var profile = new UserProfile 
        { 
            Id = profileId, 
            OwnerId = otherUserId  // Pertence a outro usuário
        };

        _mockUserContext.Setup(x => x.UserId).Returns(userId);
        _mockUserContext.Setup(x => x.FamilyId).Returns((string)null);
        _mockUserContext.Setup(x => x.ActiveProfileId).Returns(userId);
        _mockRepository.Setup(x => x.GetByIdAsync(profileId))
            .ReturnsAsync(profile);

        // Act & Assert
        await Assert.ThrowsAsync<Exceptions.ForbiddenException>(
            () => _handler.HandleAsync(new GetProfileByIdQuery { Id = profileId })
        );
    }

    [Fact]
    public async Task HandleAsync_WithLegacyNullOwnerId_ReturnsProfile()
    {
        // Arrange — Retrocompatibilidade com perfis legados
        var profileId = Guid.NewGuid().ToString();
        var profile = new UserProfile 
        { 
            Id = profileId, 
            OwnerId = null  // Legado (dev/teste)
        };

        _mockUserContext.Setup(x => x.UserId).Returns(Guid.NewGuid().ToString());
        _mockRepository.Setup(x => x.GetByIdAsync(profileId))
            .ReturnsAsync(profile);

        // Act
        var result = await _handler.HandleAsync(new GetProfileByIdQuery { Id = profileId });

        // Assert
        result.Should().NotBeNull();
    }
}
```

### Backend — xUnit Validator

```csharp
using Xunit;
using FluentAssertions;
using HomeSync.Api.Validators;
using HomeSync.Api.DTOs.Requests;

public class CreateFamilyRequestValidatorTests
{
    private readonly CreateFamilyRequestValidator _validator;

    public CreateFamilyRequestValidatorTests()
    {
        _validator = new CreateFamilyRequestValidator();
    }

    [Fact]
    public async Task Validate_WithValidName_ShouldPass()
    {
        // Arrange
        var request = new CreateFamilyRequest { Name = "Família Silva" };

        // Act
        var result = await _validator.ValidateAsync(request);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public async Task Validate_WithEmptyName_ShouldFail(string name)
    {
        // Arrange
        var request = new CreateFamilyRequest { Name = name };

        // Act
        var result = await _validator.ValidateAsync(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Name");
    }

    [Fact]
    public async Task Validate_WithNameExceedingMaxLength_ShouldFail()
    {
        // Arrange
        var request = new CreateFamilyRequest 
        { 
            Name = new string('a', 101) // 101 caracteres
        };

        // Act
        var result = await _validator.ValidateAsync(request);

        // Assert
        result.IsValid.Should().BeFalse();
    }
}
```

### Backend — xUnit Integration Test com Testcontainers

```csharp
using Xunit;
using Testcontainers.PostgreSql;
using Microsoft.EntityFrameworkCore;
using HomeSync.Api.Repositories;
using HomeSync.Api.Models;

public class PantryIntegrationTests : IAsyncLifetime
{
    private PostgreSqlContainer _container;
    private IRepository<PantryItem> _repository;
    private AppDbContext _dbContext;

    public async Task InitializeAsync()
    {
        // Arrange — Setup Postgres container
        _container = new PostgreSqlBuilder()
            .WithDatabase("testdb")
            .WithUsername("test")
            .WithPassword("test")
            .Build();

        await _container.StartAsync();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(_container.GetConnectionString())
            .Options;

        _dbContext = new AppDbContext(options);
        await _dbContext.Database.EnsureCreatedAsync();

        _repository = new SqlRepository<PantryItem>(_dbContext);
    }

    [Fact]
    public async Task CreateAsync_WithValidItem_ShouldPersist()
    {
        // Arrange
        var item = new PantryItem 
        { 
            Name = "Arroz",
            Quantity = 1000,
            Unit = "g",
            ProfileId = "profile-123"
        };

        // Act
        await _repository.CreateAsync(item);
        var saved = await _repository.GetByIdAsync(item.Id);

        // Assert
        Assert.NotNull(saved);
        Assert.Equal("Arroz", saved.Name);
    }

    public async Task DisposeAsync()
    {
        await _container.StopAsync();
        await _container.DisposeAsync();
    }
}
```

### Frontend — Jest Component Test

```typescript
import { render, screen, fireEvent, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { LoginForm } from '../LoginForm';

describe('LoginForm', () => {
  it('should render email and password inputs', () => {
    // Arrange
    render(<LoginForm />);

    // Act & Assert
    expect(screen.getByLabelText(/email/i)).toBeInTheDocument();
    expect(screen.getByLabelText(/password/i)).toBeInTheDocument();
  });

  it('should validate email format on blur', async () => {
    // Arrange
    const user = userEvent.setup();
    render(<LoginForm />);
    const emailInput = screen.getByLabelText(/email/i);

    // Act
    await user.type(emailInput, 'invalid-email');
    fireEvent.blur(emailInput);

    // Assert
    await waitFor(() => {
      expect(screen.getByText(/invalid email/i)).toBeInTheDocument();
    });
  });

  it('should call onSubmit with credentials when valid', async () => {
    // Arrange
    const user = userEvent.setup();
    const mockOnSubmit = jest.fn();
    render(<LoginForm onSubmit={mockOnSubmit} />);

    // Act
    await user.type(screen.getByLabelText(/email/i), 'user@example.com');
    await user.type(screen.getByLabelText(/password/i), 'password123');
    await user.click(screen.getByRole('button', { name: /login/i }));

    // Assert
    await waitFor(() => {
      expect(mockOnSubmit).toHaveBeenCalledWith({
        email: 'user@example.com',
        password: 'password123'
      });
    });
  });

  it('should disable submit button while loading', async () => {
    // Arrange
    const user = userEvent.setup();
    render(<LoginForm isLoading={true} />);

    // Act & Assert
    expect(screen.getByRole('button', { name: /login/i })).toBeDisabled();
  });
});
```

### Frontend — Jest API Service Mock

```typescript
import { authApi } from '../services/api';
import * as apiModule from '../services/api';

jest.mock('../services/api');

describe('API Service', () => {
  beforeEach(() => {
    jest.clearAllMocks();
  });

  it('should call login endpoint with email and password', async () => {
    // Arrange
    const mockLogin = jest.fn().mockResolvedValue({
      user: { id: '1', email: 'test@example.com' },
      token: 'jwt-token'
    });
    (authApi.login as jest.Mock) = mockLogin;

    // Act
    const result = await authApi.login('test@example.com', 'password');

    // Assert
    expect(mockLogin).toHaveBeenCalledWith('test@example.com', 'password');
    expect(result.token).toBe('jwt-token');
  });

  it('should handle network error gracefully', async () => {
    // Arrange
    const mockError = new Error('Network failed');
    (authApi.login as jest.Mock).mockRejectedValue(mockError);

    // Act & Assert
    await expect(authApi.login('test@example.com', 'password'))
      .rejects
      .toThrow('Network failed');
  });
});
```

---

## ⚙️ Configuração de Projeto de Testes

### Backend — Criar Projeto xUnit

```bash
# Na raiz
dotnet new xunit -n HomeSync.Tests -o backend/Tests

# Adicionar referências
cd backend/Tests
dotnet add reference ../HomeSync.Api.csproj
dotnet add package Moq
dotnet add package FluentAssertions
dotnet add package Testcontainers
dotnet add package Testcontainers.PostgreSql
```

### Frontend — Configurar Jest

```bash
cd frontend
npm install --save-dev jest @testing-library/react @testing-library/jest-dom jest-environment-jsdom @babel/preset-typescript
```

**jest.config.js:**
```javascript
module.exports = {
  preset: 'ts-jest',
  testEnvironment: 'jsdom',
  setupFilesAfterEnv: ['<rootDir>/jest.setup.ts'],
  moduleNameMapper: {
    '\\.(css|scss)$': 'identity-obj-proxy',
  },
  collectCoverageFrom: [
    'src/**/*.{ts,tsx}',
    '!src/**/*.d.ts',
    '!src/main.tsx',
  ],
  coverageThreshold: {
    global: {
      branches: 70,
      functions: 70,
      lines: 70,
      statements: 70,
    },
  },
};
```

**jest.setup.ts:**
```typescript
import '@testing-library/jest-dom';
```

**package.json:**
```json
{
  "scripts": {
    "test": "jest",
    "test:watch": "jest --watch",
    "test:coverage": "jest --coverage"
  }
}
```

---

## 🔄 CI/CD — GitHub Actions

**.github/workflows/tests.yml:**
```yaml
name: Tests

on: [push, pull_request]

jobs:
  backend-tests:
    runs-on: ubuntu-latest
    services:
      postgres:
        image: postgres:15
        env:
          POSTGRES_DB: test
          POSTGRES_PASSWORD: test
        options: >-
          --health-cmd pg_isready
          --health-interval 10s
          --health-timeout 5s
          --health-retries 5
        ports:
          - 5432:5432

    steps:
      - uses: actions/checkout@v3
      - uses: actions/setup-dotnet@v3
        with:
          dotnet-version: '8.0.x'
      - run: cd backend/Tests && dotnet test --verbosity normal

  frontend-tests:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v3
      - uses: actions/setup-node@v3
        with:
          node-version: '18'
      - run: cd frontend && npm ci && npm run test:coverage
      - uses: codecov/codecov-action@v3
        with:
          files: ./frontend/coverage/coverage-final.json
```

---

## 📈 Roadmap de Implementação

### **Iteração 1** — Fundação ✅ (2026-06-17)
- ✅ Criar projeto xUnit (`backend/Tests`)
- ✅ Configurar Jest no frontend
- ✅ Configurar GitHub Actions
- ✅ Criar 5 testes de exemplo (Auth crítico)
- **Total:** 44 testes passando

### **Iteração 2 + 3** — Cobertura Crítica e Alta ✅ (2026-06-17)
- ✅ Ownership: `GetPantryItemByIdQueryHandler`, `GetRecipeByIdQueryHandler`, `GetShoppingItemByIdQueryHandler`
- ✅ Commands: `CreatePantryItemCommandHandler`, `CreateRecipeCommandHandler`, `CreateFamilyCommandHandler`, `JoinFamilyCommandHandler`
- ✅ Validators: LoginRequest, RegisterRequest, CreateFamily, JoinFamily (existentes)
- ✅ Services: `TokenService` (8 testes), `PasswordHasher` (9 testes — inclui retrocompatibilidade 10k→600k)
- **Total:** 96 testes passando, 0 falhas

### **Iteração 4** — Integração (pendente)
- ⬜ Testes de integração com Testcontainers
- ⬜ E2E basics (login → criar família → criar perfil)
- ⬜ Refinamento de cobertura (gaps)

### **Iteração 5** — Frontend Jest (pendente)
- ⬜ LoginPage, SettingsPage, PantryPage
- ⬜ Aumentar coverage de 80% → 90%+

---

## 📊 Matriz de Cobertura Esperada

| Camada | Crítico | Alto | Médio | Cobertura Alvo |
|---|---|---|---|---|
| **Auth (Security)** | 100% | 90% | 70% | 95% |
| **Pantry/Recipes/Shopping** | 100% | 85% | 60% | 90% |
| **Diet/MealPlan** | 85% | 75% | 50% | 80% |
| **Validators** | 100% | 100% | — | 100% |
| **Middleware** | 100% | 90% | — | 95% |
| **Frontend Pages** | — | 80% | 70% | 80% |
| **Frontend Components** | — | 75% | 65% | 75% |

---

## 🚀 Comandos de Execução

```bash
# Backend — Executar todos os testes
cd backend/Tests
dotnet test

# Backend — Com coverage
dotnet test /p:CollectCoverage=true /p:CoverageFormat=opencover

# Frontend — Modo watch
cd frontend
npm run test:watch

# Frontend — Com coverage
npm run test:coverage
```

---

## 📝 Checklist para Começar

- [ ] Criar projeto xUnit: `dotnet new xunit -n HomeSync.Tests`
- [ ] Instalar dependências: Moq, FluentAssertions, Testcontainers
- [ ] Configurar estrutura de pastas (ver seção "Estrutura de Pastas")
- [ ] Criar `jest.config.js` no frontend
- [ ] Configurar GitHub Actions workflow
- [ ] Criar 5 testes de exemplo (usar templates acima)
- [ ] Executar `dotnet test` e `npm run test` localmente
- [ ] Fazer commit do projeto de testes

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

---

## 📌 Próximas Ações

1. **Próxima Sessão (Iteração 1):** Criar estrutura de pastas + 5 testes de exemplo
2. **Sessão Seguinte (Iterações 2–3):** Aumentar cobertura para 80% (crítico + alto)
3. **Después:** Integração e manutenção (90%+ cobertura)

Este plano é **modular** — pode ser implementado gradualmente sem impactar o produto em produção.
