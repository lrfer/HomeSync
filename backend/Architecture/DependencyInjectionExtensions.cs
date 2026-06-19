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

namespace Microsoft.Extensions.DependencyInjection
{
    public static class DependencyInjectionExtensions
    {
        public static IServiceCollection AddHomeSyncDatabase(this IServiceCollection services, IConfiguration configuration)
        {
            services.AddDbContext<AppDbContext>(options =>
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
            services.AddSingleton<HomeSync.Api.Architecture.Events.DomainEventDispatcher>();
            services.AddSingleton<HomeSync.Api.Architecture.Events.IDomainEventDispatcher>(sp => sp.GetRequiredService<HomeSync.Api.Architecture.Events.DomainEventDispatcher>());
            services.AddHostedService(sp => sp.GetRequiredService<HomeSync.Api.Architecture.Events.DomainEventDispatcher>());
            services.AddSingleton<HomeSync.Api.Architecture.CQRS.IMediatorBus, HomeSync.Api.Architecture.CQRS.MediatorBus>();
            services.AddScoped<HomeSync.Api.Architecture.CQRS.IUnitOfWork, HomeSync.Api.Architecture.CQRS.EfUnitOfWork>();

            // Handlers
            services.AddScoped<HomeSync.Api.DomainEvents.ShoppingEventsHandler>();
            services.AddScoped<HomeSync.Api.Architecture.Events.IDomainEventHandler<HomeSync.Api.DomainEvents.RecipeCookedEvent>, HomeSync.Api.DomainEvents.RecipeCookedEventHandler>();
            services.AddScoped<HomeSync.Api.Architecture.Events.IDomainEventHandler<HomeSync.Api.DomainEvents.ShoppingItemCreatedEvent>>(sp => sp.GetRequiredService<HomeSync.Api.DomainEvents.ShoppingEventsHandler>());
            services.AddScoped<HomeSync.Api.Architecture.Events.IDomainEventHandler<HomeSync.Api.DomainEvents.ShoppingItemCheckedEvent>>(sp => sp.GetRequiredService<HomeSync.Api.DomainEvents.ShoppingEventsHandler>());
            services.AddScoped<HomeSync.Api.Architecture.Events.IDomainEventHandler<HomeSync.Api.DomainEvents.ShoppingItemEditedEvent>>(sp => sp.GetRequiredService<HomeSync.Api.DomainEvents.ShoppingEventsHandler>());
            services.AddScoped<HomeSync.Api.Architecture.Events.IDomainEventHandler<HomeSync.Api.DomainEvents.ShoppingItemDeletedEvent>>(sp => sp.GetRequiredService<HomeSync.Api.DomainEvents.ShoppingEventsHandler>());
            services.AddScoped<HomeSync.Api.Architecture.Events.IDomainEventHandler<HomeSync.Api.DomainEvents.ShoppingItemsClearedEvent>>(sp => sp.GetRequiredService<HomeSync.Api.DomainEvents.ShoppingEventsHandler>());
            services.AddScoped<HomeSync.Api.Architecture.Events.IDomainEventHandler<HomeSync.Api.DomainEvents.ShoppingItemsBatchImportedEvent>>(sp => sp.GetRequiredService<HomeSync.Api.DomainEvents.ShoppingEventsHandler>());
            services.AddScoped<HomeSync.Api.Architecture.Events.IDomainEventHandler<HomeSync.Api.DomainEvents.ShoppingItemCheckedEvent>, HomeSync.Api.DomainEvents.ShoppingItemCheckedBusinessHandler>();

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

        public static IServiceCollection AddHomeSyncServices(this IServiceCollection services)
        {
            services.AddMemoryCache();
            services.AddHttpClient();

            // Data Protection para cifrar TwoFactorSecret em repouso
            services.AddDataProtection()
                .SetApplicationName("HomeSync")
                .PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(AppContext.BaseDirectory, "dp-keys")));
            services.AddScoped<ITotpSecretProtector, TotpSecretProtector>();

            services.AddSingleton<ITokenService, TokenService>();
            services.AddSingleton<UnitConverterService>();
            services.AddScoped<IOcrSanitizerService, OcrSanitizerService>();
            services.AddScoped<IMacronutrientEngine, MacronutrientEngine>();
            services.AddTransient<IAiAssistantService, GeminiService>();
            services.AddTransient<IEmailService, SmtpEmailService>();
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
