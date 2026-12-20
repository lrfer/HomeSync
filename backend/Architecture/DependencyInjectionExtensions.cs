using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using HomeSync.Api.Middleware;
using HomeSync.Api.Services;
using HomeSync.Api.Services.Implementations;
using HomeSync.Api.Repositories;
using HomeSync.Api.Models;
using FluentValidation;
using HomeSync.Api.Architecture.Events;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.DomainEvents;

namespace Microsoft.Extensions.DependencyInjection
{
    public static class DependencyInjectionExtensions
    {
        public static IServiceCollection AddHomeSyncDatabase(this IServiceCollection services, IConfiguration configuration)
        {
            services.AddDbContext<AppDbContext>(options =>
                options.UseNpgsql(configuration.GetConnectionString("DefaultConnection")), ServiceLifetime.Scoped, ServiceLifetime.Singleton);
            
            services.AddDbContextFactory<AppDbContext>(options =>
                options.UseNpgsql(configuration.GetConnectionString("DefaultConnection")));
            
            return services;
        }

        public static IServiceCollection AddHomeSyncRepositories(this IServiceCollection services)
        {
            services.AddScoped(typeof(IRepository<>), typeof(SqlRepository<>));
            services.AddScoped<IRecipeRepository, RecipeRepository>();
            services.AddScoped<IDietLogRepository, DietLogRepository>();
            return services;
        }

        public static IServiceCollection AddHomeSyncCqrs(this IServiceCollection services)
        {
            services.AddScoped<ScopedDomainEventDispatcher>();
            services.AddScoped<IDomainEventDispatcher>(sp => sp.GetRequiredService<ScopedDomainEventDispatcher>());
            // R23-A2: eventos persistidos no outbox (mesma transação do comando) e processados em
            // background com lease — sobrevivem a queda do processo e a múltiplas réplicas.
            services.AddScoped<IOutboxWriter, EfOutboxWriter>();
            services.AddSingleton<IOutboxSignal, OutboxSignal>();
            services.AddHostedService<OutboxProcessor>();
            services.AddScoped<IMediatorBus, MediatorBus>();
            services.AddScoped<IUnitOfWork, EfUnitOfWork>();
            services.AddScoped<IScopedStateReset>(sp => (IScopedStateReset)sp.GetRequiredService<IUnitOfWork>());
            // Ações que só rodam após o commit do escopo do evento (ex.: broadcast SignalR).
            services.AddScoped<IPostCommitQueue, PostCommitQueue>();

            // Handlers
            services.AddScoped<ShoppingEventsHandler>();
            services.AddScoped<IDomainEventHandler<RecipeCookedEvent>, RecipeCookedEventHandler>();
            services.AddScoped<IDomainEventHandler<ShoppingItemCreatedEvent>>(sp => sp.GetRequiredService<ShoppingEventsHandler>());
            services.AddScoped<IDomainEventHandler<ShoppingItemCheckedEvent>>(sp => sp.GetRequiredService<ShoppingEventsHandler>());
            services.AddScoped<IDomainEventHandler<ShoppingItemEditedEvent>>(sp => sp.GetRequiredService<ShoppingEventsHandler>());
            services.AddScoped<IDomainEventHandler<ShoppingItemDeletedEvent>>(sp => sp.GetRequiredService<ShoppingEventsHandler>());
            services.AddScoped<IDomainEventHandler<ShoppingItemsClearedEvent>>(sp => sp.GetRequiredService<ShoppingEventsHandler>());
            services.AddScoped<IDomainEventHandler<ShoppingItemsBatchImportedEvent>>(sp => sp.GetRequiredService<ShoppingEventsHandler>());
            services.AddScoped<IDomainEventHandler<ShoppingListFinishedEvent>>(sp => sp.GetRequiredService<ShoppingEventsHandler>());
            services.AddScoped<IDomainEventHandler<PurchaseRecordedEvent>>(sp => sp.GetRequiredService<ShoppingEventsHandler>());
            // Histórico de recompra: só o que foi de fato COMPRADO (finalização/nota), não cada marcação.
            services.AddScoped<IDomainEventHandler<ShoppingItemsPurchasedEvent>, ShoppingItemsPurchasedHandler>();

            // Automatic registration of CQRS Handlers (optimized single pass)
            var assembly = typeof(DependencyInjectionExtensions).Assembly;
            var handlerTypes = assembly.GetTypes()
                .Where(t => !t.IsAbstract && !t.IsInterface);

            foreach (var type in handlerTypes)
            {
                var interfaces = type.GetInterfaces().Where(i => i.IsGenericType);
                foreach (var @interface in interfaces)
                {
                    var genericDef = @interface.GetGenericTypeDefinition();
                    if (genericDef == typeof(HomeSync.Api.Architecture.CQRS.ICommandHandler<>) ||
                        genericDef == typeof(HomeSync.Api.Architecture.CQRS.ICommandHandler<,>) ||
                        genericDef == typeof(HomeSync.Api.Architecture.CQRS.IQueryHandler<,>))
                    {
                        services.AddScoped(@interface, type);
                    }
                }
            }

            return services;
        }

        public static IServiceCollection AddHomeSyncServices(this IServiceCollection services, IConfiguration configuration)
        {
            // Atalhos de auth de desenvolvimento: opt-in explícito, default false mesmo em Development.
            services.Configure<HomeSync.Api.Architecture.Security.DevAuthOptions>(
                configuration.GetSection(HomeSync.Api.Architecture.Security.DevAuthOptions.SectionName));
            services.Configure<HomeSync.Api.Features.Auth.Services.GoogleAuthOptions>(
                configuration.GetSection(HomeSync.Api.Features.Auth.Services.GoogleAuthOptions.SectionName));
            services.AddSingleton<HomeSync.Api.Features.Auth.Services.IGoogleIdTokenValidator,
                HomeSync.Api.Features.Auth.Services.GoogleIdTokenValidator>();

            services.Configure<HomeSync.Api.Services.UnitConverterService.DensityConfig>(configuration);
            services.Configure<HomeSync.Api.Services.Implementations.SmtpEmailService.SmtpSettings>(configuration.GetSection("Email"));
            services.AddHttpClient("GitHub");

            var redisConn = configuration.GetConnectionString("Redis");
            if (!string.IsNullOrEmpty(redisConn))
            {
                services.AddStackExchangeRedisCache(options =>
                {
                    options.Configuration = redisConn;
                    options.InstanceName = "HomeSync_";
                });

                // Conexão direta para o que o IDistributedCache não oferece (INCR atômico).
                // AbortOnConnectFail=false: Redis fora do ar no boot não derruba a API — ela
                // reconecta sozinha e, enquanto isso, quem depende dele degrada (fail-open).
                services.AddSingleton<StackExchange.Redis.IConnectionMultiplexer>(_ =>
                {
                    var options = StackExchange.Redis.ConfigurationOptions.Parse(redisConn);
                    options.AbortOnConnectFail = false;
                    return StackExchange.Redis.ConnectionMultiplexer.Connect(options);
                });
                services.AddSingleton<HomeSync.Api.Features.Auth.Services.ILoginAttemptTracker,
                    HomeSync.Api.Features.Auth.Services.RedisLoginAttemptTracker>();
            }
            else
            {
                services.AddDistributedMemoryCache(); // Fallback for testing
                services.AddSingleton<HomeSync.Api.Features.Auth.Services.ILoginAttemptTracker,
                    HomeSync.Api.Features.Auth.Services.InMemoryLoginAttemptTracker>();
            }

            // Cache resiliente de permissões (fail-open, JSON-safe, TTL único) sobre o IDistributedCache.
            services.AddSingleton<IUserPermissionsCache, UserPermissionsCache>();

            services.AddHttpClient();
            services.AddHttpClient("Gemini", client => 
            {
                client.Timeout = TimeSpan.FromSeconds(30);
            });
            services.AddHttpClient("OpenFoodFacts", client =>
            {
                client.Timeout = TimeSpan.FromSeconds(15);
                client.MaxResponseContentBufferSize = 2 * 1024 * 1024; // 2 MB limit
                client.DefaultRequestHeaders.Add("User-Agent", "HomeSyncApp/1.0 (Luiz@HomeSync.com)");
            });

            // Data Protection para cifrar TwoFactorSecret em repouso
            services.AddDataProtection()
                .SetApplicationName("HomeSync")
                .PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(AppContext.BaseDirectory, "dp-keys")));
            services.AddScoped<ITotpSecretProtector, TotpSecretProtector>();

            // R22-B7: expurgo periódico de refresh tokens e tokens de reset mortos.
            services.AddHostedService<ExpiredTokenCleanupService>();

            services.AddSingleton<ITokenService, TokenService>();
            services.AddSingleton<IUnitConverterService, UnitConverterService>();
            services.AddScoped<IOcrSanitizerService, OcrSanitizerService>();
            services.AddScoped<ITagService, TagService>();
            // Quem guarda estado durante o comando entra aqui: o MediatorBus descarta tudo antes
            // de repetir um comando que esbarrou em índice único (ver IScopedStateReset).
            services.AddScoped<HomeSync.Api.Architecture.CQRS.IScopedStateReset>(sp =>
                (HomeSync.Api.Architecture.CQRS.IScopedStateReset)sp.GetRequiredService<ITagService>());
            services.AddScoped<HomeSync.Api.Features.Shopping.Services.IShoppingTagResolver, HomeSync.Api.Features.Shopping.Services.ShoppingTagResolver>();
            services.AddScoped<HomeSync.Api.Features.Shopping.Services.IPantryRestockService, HomeSync.Api.Features.Shopping.Services.PantryRestockService>();

            // Nutrição
            services.AddScoped<HomeSync.Api.Services.NutritionProviders.INutritionProvider, HomeSync.Api.Services.NutritionProviders.LocalCatalogProvider>();
            services.AddScoped<HomeSync.Api.Services.NutritionProviders.INutritionProvider, HomeSync.Api.Services.NutritionProviders.GlobalCatalogProvider>();
            services.AddScoped<HomeSync.Api.Services.NutritionProviders.INutritionProvider, HomeSync.Api.Services.NutritionProviders.OpenFoodFactsProvider>();
            services.AddScoped<HomeSync.Api.Services.NutritionProviders.INutritionProvider, HomeSync.Api.Services.NutritionProviders.GenericFallbackProvider>();
            services.AddScoped<IMacronutrientEngine, MacronutrientEngine>();

            services.AddTransient<IAiAssistantService, GeminiService>();
            services.AddTransient<IEmailService, SmtpEmailService>();
            services.AddScoped<HomeSync.Api.Features.Recipes.Services.IRecipeAvailabilityCalculator, HomeSync.Api.Features.Recipes.Services.RecipeAvailabilityCalculator>();
            // R17-B4: escritas compartilhadas (mesmo escopo/UoW) — evitam SendAsync aninhado no bus.
            services.AddScoped<HomeSync.Api.Features.Auth.Services.IFamilyAdminTransferService, HomeSync.Api.Features.Auth.Services.FamilyAdminTransferService>();
            // R22: migração de ativos compartilhados entre casas (entrar em família / excluir conta).
            services.AddScoped<HomeSync.Api.Features.Auth.Services.IHouseholdDataMigrationService, HomeSync.Api.Features.Auth.Services.HouseholdDataMigrationService>();
            services.AddScoped<HomeSync.Api.Features.Diet.Services.IDietLogWriter, HomeSync.Api.Features.Diet.Services.DietLogWriter>();
            services.AddScoped<HomeSync.Api.Features.MealPlan.Services.IMealPlanWriter, HomeSync.Api.Features.MealPlan.Services.MealPlanWriter>();
            services.AddSingleton<HomeSync.Api.Architecture.Security.ISuperAdminPolicy, HomeSync.Api.Architecture.Security.SuperAdminPolicy>();
            services.AddHttpContextAccessor();
            services.AddTransient<IUserContext, UserContext>();
            return services;
        }

        public static IServiceCollection AddHomeSyncAuthentication(this IServiceCollection services, IConfiguration configuration, bool isDevelopment)
        {
            var secret = configuration["Jwt:Secret"];
            if (string.IsNullOrEmpty(secret))
            {
                throw new InvalidOperationException("A chave secreta JWT (Jwt:Secret) não está configurada! Certifique-se de definir a variável JWT_SECRET nas configurações de ambiente.");
            }
            var key = Encoding.UTF8.GetBytes(secret);

            services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            })
            .AddJwtBearer(options =>
            {
                options.RequireHttpsMetadata = !isDevelopment;
                options.SaveToken = true;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(key),
                    ValidateIssuer = true,
                    ValidIssuer = "homesync-api",
                    ValidateAudience = true,
                    ValidAudience = "homesync-app",
                    ClockSkew = TimeSpan.Zero
                };
                options.Events = new JwtBearerEvents
                {
                    OnMessageReceived = context =>
                    {
                        var accessToken = context.Request.Query["access_token"];
                        var path = context.HttpContext.Request.Path;
                        if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/api/sync-hub"))
                        {
                            context.Token = accessToken;
                        }
                        return Task.CompletedTask;
                    }
                };
            });

            return services;
        }

        public static IServiceCollection AddHomeSyncAuthorization(this IServiceCollection services)
        {
            services.AddScoped<Microsoft.AspNetCore.Authorization.IAuthorizationHandler, HomeSync.Api.Authorization.TabAuthorizationHandler>();
            services.AddAuthorization(options =>
            {
                options.AddPolicy("RequiresRecipes",  p => p.Requirements.Add(new HomeSync.Api.Authorization.TabRequirement(HomeSync.Api.Models.AllowedTabs.Recipes)));
                options.AddPolicy("RequiresShopping", p => p.Requirements.Add(new HomeSync.Api.Authorization.TabRequirement(HomeSync.Api.Models.AllowedTabs.Shopping)));
                options.AddPolicy("RequiresPantry",   p => p.Requirements.Add(new HomeSync.Api.Authorization.TabRequirement(HomeSync.Api.Models.AllowedTabs.Pantry)));
                options.AddPolicy("RequiresDiet",     p => p.Requirements.Add(new HomeSync.Api.Authorization.TabRequirement(HomeSync.Api.Models.AllowedTabs.Diet)));
            });
            return services;
        }
    }
}
