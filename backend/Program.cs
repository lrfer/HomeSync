using HomeSync.Api.Middleware;
using HomeSync.Api.Services;
using HomeSync.Api.Repositories;
using HomeSync.Api.Hubs;
using HomeSync.Api.Filters;
using FluentValidation;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using HomeSync.Api.Models;
using Swashbuckle.AspNetCore.SwaggerGen;
using Microsoft.OpenApi.Models;
using Scalar.AspNetCore;
using HomeSync.Api.Repositories.Sqlite;
using Microsoft.EntityFrameworkCore;


var builder = WebApplication.CreateBuilder(args);

// === Configuração do PostgreSQL ===
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

// === Registrar Repositórios SQL ===
builder.Services.AddScoped(typeof(IRepository<>), typeof(SqlRepository<>));
builder.Services.AddScoped<IRecipeRepository, RecipeRepository>();
builder.Services.AddScoped<IDietLogRepository, DietLogRepository>();

// === Registrar CQRS e Eventos de Domínio ===
builder.Services.AddSingleton<HomeSync.Api.Architecture.Events.DomainEventDispatcher>();
builder.Services.AddSingleton<HomeSync.Api.Architecture.Events.IDomainEventDispatcher>(sp => sp.GetRequiredService<HomeSync.Api.Architecture.Events.DomainEventDispatcher>());
builder.Services.AddHostedService(sp => sp.GetRequiredService<HomeSync.Api.Architecture.Events.DomainEventDispatcher>());
builder.Services.AddSingleton<HomeSync.Api.Architecture.CQRS.IMediatorBus, HomeSync.Api.Architecture.CQRS.MediatorBus>();

// Handlers
builder.Services.AddScoped<HomeSync.Api.DomainEvents.ShoppingEventsHandler>();
builder.Services.AddScoped<HomeSync.Api.Architecture.Events.IDomainEventHandler<HomeSync.Api.DomainEvents.RecipeCookedEvent>, HomeSync.Api.DomainEvents.RecipeCookedEventHandler>();
builder.Services.AddScoped<HomeSync.Api.Architecture.Events.IDomainEventHandler<HomeSync.Api.DomainEvents.ShoppingItemCreatedEvent>>(sp => sp.GetRequiredService<HomeSync.Api.DomainEvents.ShoppingEventsHandler>());
builder.Services.AddScoped<HomeSync.Api.Architecture.Events.IDomainEventHandler<HomeSync.Api.DomainEvents.ShoppingItemCheckedEvent>>(sp => sp.GetRequiredService<HomeSync.Api.DomainEvents.ShoppingEventsHandler>());
builder.Services.AddScoped<HomeSync.Api.Architecture.Events.IDomainEventHandler<HomeSync.Api.DomainEvents.ShoppingItemEditedEvent>>(sp => sp.GetRequiredService<HomeSync.Api.DomainEvents.ShoppingEventsHandler>());
builder.Services.AddScoped<HomeSync.Api.Architecture.Events.IDomainEventHandler<HomeSync.Api.DomainEvents.ShoppingItemDeletedEvent>>(sp => sp.GetRequiredService<HomeSync.Api.DomainEvents.ShoppingEventsHandler>());
builder.Services.AddScoped<HomeSync.Api.Architecture.Events.IDomainEventHandler<HomeSync.Api.DomainEvents.ShoppingItemsClearedEvent>>(sp => sp.GetRequiredService<HomeSync.Api.DomainEvents.ShoppingEventsHandler>());
builder.Services.AddScoped<HomeSync.Api.Architecture.Events.IDomainEventHandler<HomeSync.Api.DomainEvents.ShoppingItemsBatchImportedEvent>>(sp => sp.GetRequiredService<HomeSync.Api.DomainEvents.ShoppingEventsHandler>());
// === Automatic registration of CQRS Handlers ===
var assemblies = new[] { typeof(Program).Assembly };
foreach (var assembly in assemblies)
{
    var types = assembly.GetTypes().Where(t => !t.IsAbstract && !t.IsInterface);
    foreach (var type in types)
    {
        var commandHandlerInterfaces = type.GetInterfaces()
            .Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(HomeSync.Api.Architecture.CQRS.ICommandHandler<>));
        foreach (var @interface in commandHandlerInterfaces)
        {
            builder.Services.AddScoped(@interface, type);
        }

        var commandResultHandlerInterfaces = type.GetInterfaces()
            .Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(HomeSync.Api.Architecture.CQRS.ICommandHandler<,>));
        foreach (var @interface in commandResultHandlerInterfaces)
        {
            builder.Services.AddScoped(@interface, type);
        }

        var queryHandlerInterfaces = type.GetInterfaces()
            .Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(HomeSync.Api.Architecture.CQRS.IQueryHandler<,>));
        foreach (var @interface in queryHandlerInterfaces)
        {
            builder.Services.AddScoped(@interface, type);
        }
    }
}

// === Registrar Serviços ===
builder.Services.AddMemoryCache();
builder.Services.AddHttpClient();
builder.Services.AddSingleton<ITokenService, TokenService>();
builder.Services.AddSingleton<UnitConverterService>();
builder.Services.AddScoped<IOcrSanitizerService, OcrSanitizerService>();
builder.Services.AddScoped<IMacronutrientEngine, MacronutrientEngine>();
builder.Services.AddTransient<IIAService, GeminiService>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddTransient<IUserContext, UserContext>();

// === JWT Bearer Authentication ===
var secret = builder.Configuration["Jwt:Secret"];
if (builder.Environment.IsProduction() && string.IsNullOrEmpty(secret))
{
    throw new InvalidOperationException("Chave secreta JWT (Jwt:Secret) não está configurada para o ambiente de produção!");
}
secret ??= "SuperSecretKeyForHomeSyncDevelopmentPhaseOnly2026!";
var key = Encoding.UTF8.GetBytes(secret);

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.RequireHttpsMetadata = false;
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

// === Autorização com Políticas de Tab ===
builder.Services.AddScoped<Microsoft.AspNetCore.Authorization.IAuthorizationHandler, HomeSync.Api.Authorization.TabAuthorizationHandler>();
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("RequiresRecipes",  p => p.Requirements.Add(new HomeSync.Api.Authorization.TabRequirement(HomeSync.Api.Models.AllowedTabs.Recipes)));
    options.AddPolicy("RequiresShopping", p => p.Requirements.Add(new HomeSync.Api.Authorization.TabRequirement(HomeSync.Api.Models.AllowedTabs.Shopping)));
    options.AddPolicy("RequiresPantry",   p => p.Requirements.Add(new HomeSync.Api.Authorization.TabRequirement(HomeSync.Api.Models.AllowedTabs.Pantry)));
    options.AddPolicy("RequiresDiet",     p => p.Requirements.Add(new HomeSync.Api.Authorization.TabRequirement(HomeSync.Api.Models.AllowedTabs.Diet)));
});

// === AutoMapper & FluentValidation ===
builder.Services.AddAutoMapper(cfg => {}, typeof(Program));
builder.Services.AddValidatorsFromAssemblyContaining<Program>();

// === SignalR ===
builder.Services.AddSignalR();

// === Rate Limiting ===
builder.Services.AddRateLimiter(options =>
{
    options.AddFixedWindowLimiter("LoginPolicy", opt =>
    {
        opt.Window = TimeSpan.FromMinutes(1);
        opt.PermitLimit = 10;
        opt.QueueLimit = 0;
        opt.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
    });
    options.AddFixedWindowLimiter("LogsClientPolicy", opt =>
    {
        opt.Window = TimeSpan.FromMinutes(1);
        opt.PermitLimit = 20;
        opt.QueueLimit = 0;
        opt.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
    });
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
});

// === Controllers e OpenAPI ===
builder.Services.AddControllers(options =>
{
    options.Filters.Add<ValidationFilterAttribute>();
});
builder.Services.AddEndpointsApiExplorer();

// === OpenAPI Generation (Swashbuckle) - Scalar irá consumir o JSON ===
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new()
    {
        Title = "HomeSync API",
        Version = "v1",
        Description = "API do HomeSync"
    });
    
    c.MapType<Microsoft.AspNetCore.Http.IFormFile>(() => new OpenApiSchema
    {
        Type = "string",
        Format = "binary"
    });

    var xmlFile = $"{System.Reflection.Assembly.GetExecutingAssembly().GetName().Name}.xml";
    var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
    if (File.Exists(xmlPath))
    {
        c.IncludeXmlComments(xmlPath);
    }
});

// === CORS (permitir chamadas do frontend React e SignalR Credentials) ===
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        if (builder.Environment.IsDevelopment())
        {
            policy.SetIsOriginAllowed(origin => true)
                  .AllowAnyMethod()
                  .AllowAnyHeader()
                  .AllowCredentials();
        }
        else
        {
            // Em produção, lê origens permitidas da configuração
            var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() 
                ?? new[] { "http://localhost:5173", "http://localhost:3000" }; // fallback seguro local
            policy.WithOrigins(allowedOrigins)
                  .AllowAnyMethod()
                  .AllowAnyHeader()
                  .AllowCredentials();
        }
    });
});

var app = builder.Build();

// === Inicializar PostgreSQL ===
int retries = 15;
while (retries > 0)
{
    try
    {
        using (var scope = app.Services.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            dbContext.Database.EnsureCreated();
            
            try
            {
                dbContext.Database.ExecuteSqlRaw(@"
                    CREATE TABLE IF NOT EXISTS ""PurchaseHistories"" (
                        ""Id"" text PRIMARY KEY,
                        ""Version"" integer NOT NULL,
                        ""Name"" text NOT NULL,
                        ""ProfileId"" text,
                        ""TimesBought"" integer NOT NULL,
                        ""LastBoughtAt"" timestamp with time zone NOT NULL
                    );
                ");
                dbContext.Database.ExecuteSqlRaw(@"
                    ALTER TABLE ""IngredientesBases"" ADD COLUMN IF NOT EXISTS ""FrequenciaUso"" integer NOT NULL DEFAULT 0;
                ");
                dbContext.Database.ExecuteSqlRaw(@"
                    ALTER TABLE ""UserProfiles"" ADD COLUMN IF NOT EXISTS ""OwnerId"" text;
                ");
                dbContext.Database.ExecuteSqlRaw(@"
                    CREATE TABLE IF NOT EXISTS ""RefreshTokens"" (
                        ""Id"" text PRIMARY KEY,
                        ""Version"" integer NOT NULL DEFAULT 0,
                        ""UserId"" text NOT NULL,
                        ""Token"" text NOT NULL,
                        ""ExpiresAt"" timestamp with time zone NOT NULL,
                        ""IsRevoked"" boolean NOT NULL DEFAULT false,
                        ""CreatedAt"" timestamp with time zone NOT NULL
                    );
                    CREATE UNIQUE INDEX IF NOT EXISTS ""IX_RefreshTokens_Token"" ON ""RefreshTokens"" (""Token"");
                    CREATE INDEX IF NOT EXISTS ""IX_RefreshTokens_UserId"" ON ""RefreshTokens"" (""UserId"");
                ");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[PostgreSQL Startup] Erro ao assegurar banco / colunas adicionais: {ex.Message}");
            }
            
            // Auto-seed do superadmin se ele não existir no PostgreSQL
            var adminSeedEmail = builder.Configuration["AdminSeed:Email"];
            var adminSeedPassword = builder.Configuration["AdminSeed:Password"];
            if (!string.IsNullOrEmpty(adminSeedEmail) && !string.IsNullOrEmpty(adminSeedPassword))
            {
                var cleanEmail = adminSeedEmail.ToLowerInvariant().Trim();
                var adminUser = dbContext.Users.FirstOrDefault(u => u.Email == cleanEmail);
                if (adminUser == null)
                {
                    adminUser = new User
                    {
                        Id = Guid.NewGuid().ToString(),
                        Email = cleanEmail,
                        Name = "Admin",
                        Role = "SystemAdmin",
                        PasswordHash = HomeSync.Api.Helpers.PasswordHasher.HashPassword(adminSeedPassword),
                        AllowedTabs = new List<string> { "recipes", "shopping", "pantry", "diet", "dashboard", "remove_member" }
                    };
                    dbContext.Users.Add(adminUser);
                    dbContext.SaveChanges();
                    Console.WriteLine($"[PostgreSQL Startup] Superadmin '{cleanEmail}' criado com sucesso.");
                }
                else
                {
                    Console.WriteLine("[PostgreSQL Startup] Banco de dados PostgreSQL inicializado e populado com sucesso.");
                }
            }
        }
        break; // Sucesso, sai do loop de tentativas
    }
    catch (Exception ex)
    {
        retries--;
        Console.WriteLine($"[PostgreSQL Startup] Erro ao configurar banco de dados PostgreSQL (tentativas restantes: {retries}): {ex.Message}");
        if (retries == 0)
        {
            Console.WriteLine("[PostgreSQL Startup] Falha crítica: não foi possível inicializar o banco de dados após todas as tentativas.");
            throw;
        }
        System.Threading.Thread.Sleep(2000); // Aguarda 2 segundos antes de tentar novamente
    }
}

// === Middleware de Erros Global ===
app.UseMiddleware<GlobalExceptionMiddleware>();

// === CORS ===
app.UseCors("AllowFrontend");

app.UseRateLimiter();

app.UseAuthentication();
app.UseAuthorization();

// === Permission Middleware ===
app.UseMiddleware<PermissionMiddleware>();

// === Mapear Controllers (DEVE SER ANTES de UseSwagger para descobrir endpoints) ===
app.MapControllers();

// === Mapear SignalR Hubs ===
app.MapHub<SyncHub>("/api/sync-hub");

// === OpenAPI JSON Endpoint (usado pelo Scalar) ===
app.UseSwagger();

// === Scalar UI - Documentação OpenAPI ===
app.MapScalarApiReference(options =>
{
    // Ensina o Scalar a procurar o JSON gerado pelo Swashbuckle
    options.WithOpenApiRoutePattern("/swagger/v1/swagger.json");
});

app.Run();
