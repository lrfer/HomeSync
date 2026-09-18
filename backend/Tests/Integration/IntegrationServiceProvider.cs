using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Architecture.Events;
using HomeSync.Api.Architecture.Security;
using HomeSync.Api.Repositories;
using HomeSync.Api.Repositories.Interfaces;
using HomeSync.Api.Repositories.Implementations;
using HomeSync.Api.Services;
using HomeSync.Api.Services.Implementations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace HomeSync.Api.Tests.Integration;

/// <summary>
/// Constrói um ServiceProvider que espelha a DI de produção, apontando para o Postgres de teste
/// (Testcontainers). Compartilhado pelos testes de edge case; captura o IUserContext mockado para
/// permitir alternar o perfil ativo em cenários multi-perfil (isolamento/IDOR).
/// </summary>
public static class IntegrationServiceProvider
{
    /// <param name="configure">
    /// Registros extras aplicados por último — sobrepõem os padrões (ex.: trocar o dispatcher no-op
    /// pelo real para exercitar o outbox).
    /// </param>
    public static ServiceProvider Build(
        IntegrationTestFixture fixture,
        string profileId,
        out Mock<IUserContext> userContextMock,
        Action<IServiceCollection>? configure = null)
    {
        var services = new ServiceCollection();

        services.AddDbContext<AppDbContext>(options =>
            options.UseNpgsql(fixture.ConnectionString), ServiceLifetime.Scoped);

        services.AddScoped(typeof(IRepository<>), typeof(SqlRepository<>));
        services.AddScoped<IRecipeRepository, RecipeRepository>();
        services.AddScoped<IDietLogRepository, DietLogRepository>();

        // Serviços Scoped consumidos pelos handlers (R17-B4) — mesmos da DI de produção.
        services.AddScoped<HomeSync.Api.Features.Recipes.Services.IRecipeAvailabilityCalculator, HomeSync.Api.Features.Recipes.Services.RecipeAvailabilityCalculator>();
        services.AddScoped<HomeSync.Api.Features.Auth.Services.IFamilyAdminTransferService, HomeSync.Api.Features.Auth.Services.FamilyAdminTransferService>();
        // R22: migração de ativos compartilhados entre casas (JoinFamily / DeleteUserAccount).
        services.AddScoped<HomeSync.Api.Features.Auth.Services.IHouseholdDataMigrationService, HomeSync.Api.Features.Auth.Services.HouseholdDataMigrationService>();
        services.AddScoped<HomeSync.Api.Features.Auth.Services.ILoginAttemptTracker, HomeSync.Api.Features.Auth.Services.InMemoryLoginAttemptTracker>();
        // Login com Google desligado (sem ClientIds): nenhum teste de integração fala com o Google.
        services.AddSingleton<HomeSync.Api.Features.Auth.Services.IGoogleIdTokenValidator>(new HomeSync.Api.Features.Auth.Services.GoogleIdTokenValidator(
            Microsoft.Extensions.Options.Options.Create(new HomeSync.Api.Features.Auth.Services.GoogleAuthOptions())));
        services.AddScoped<HomeSync.Api.Features.Diet.Services.IDietLogWriter, HomeSync.Api.Features.Diet.Services.DietLogWriter>();
        services.AddScoped<HomeSync.Api.Features.MealPlan.Services.IMealPlanWriter, HomeSync.Api.Features.MealPlan.Services.MealPlanWriter>();
        services.AddScoped<ITagService, TagService>();
        services.AddScoped<HomeSync.Api.Features.Shopping.Services.IShoppingTagResolver, HomeSync.Api.Features.Shopping.Services.ShoppingTagResolver>();
        services.AddScoped<HomeSync.Api.Features.Shopping.Services.IPantryRestockService, HomeSync.Api.Features.Shopping.Services.PantryRestockService>();
        services.AddOptions();
        services.Configure<UnitConverterService.DensityConfig>(_ => { });
        services.AddSingleton<IUnitConverterService, UnitConverterService>();

        services.AddScoped<IUnitOfWork, EfUnitOfWork>();
        services.AddScoped<IMediatorBus, MediatorBus>();

        var mockUserContext = new Mock<IUserContext>();
        mockUserContext.Setup(x => x.ActiveProfileId).Returns(profileId);
        mockUserContext.Setup(x => x.UserId).Returns(profileId);
        services.AddSingleton(mockUserContext.Object);
        userContextMock = mockUserContext;

        services.AddSingleton<IDistributedCache>(
            new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions())));
        services.AddSingleton<IUserPermissionsCache>(sp =>
            new UserPermissionsCache(
                sp.GetRequiredService<IDistributedCache>(),
                NullLogger<UserPermissionsCache>.Instance));

        var mockSuperAdmin = new Mock<ISuperAdminPolicy>();
        mockSuperAdmin.Setup(x => x.IsSuperAdmin(It.IsAny<string>())).Returns(false);
        services.AddSingleton(mockSuperAdmin.Object);

        // Dispatcher no-op — os eventos de domínio são exercitados diretamente nos testes de handler.
        var mockEventDispatcher = new Mock<IDomainEventDispatcher>();
        services.AddSingleton(mockEventDispatcher.Object);

        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddLogging();

        // Auto-registra todos os handlers CQRS do assembly principal (igual à produção).
        var assembly = typeof(MediatorBus).Assembly;
        foreach (var type in assembly.GetTypes().Where(t => !t.IsAbstract && !t.IsInterface))
        {
            foreach (var @interface in type.GetInterfaces().Where(i => i.IsGenericType))
            {
                var genericDef = @interface.GetGenericTypeDefinition();
                if (genericDef == typeof(ICommandHandler<>) ||
                    genericDef == typeof(ICommandHandler<,>) ||
                    genericDef == typeof(IQueryHandler<,>))
                {
                    services.AddScoped(@interface, type);
                }
            }
        }

        configure?.Invoke(services);
        return services.BuildServiceProvider();
    }
}
