using HomeSync.Api.Middleware;
using HomeSync.Api.Services;
using HomeSync.Api.Settings;
using HomeSync.Api.Repositories;
using HomeSync.Api.Hubs;
using HomeSync.Api.Filters;
using MongoDB.Driver;
using FluentValidation;
using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using HomeSync.Api.Models;
using Swashbuckle.AspNetCore.SwaggerGen;
using Microsoft.OpenApi.Models;
using Scalar.AspNetCore;


var builder = WebApplication.CreateBuilder(args);

// === Configuração do MongoDB ===
builder.Services.Configure<MongoDbSettings>(
    builder.Configuration.GetSection("MongoDb"));

// === Registrar Conexão do MongoDB Otimizada (Singletons) ===
builder.Services.AddSingleton<IMongoClient>(sp =>
{
    var settings = sp.GetRequiredService<IOptions<MongoDbSettings>>().Value;
    return new MongoClient(settings.ConnectionString);
});
builder.Services.AddSingleton<IMongoDatabase>(sp =>
{
    var client = sp.GetRequiredService<IMongoClient>();
    var settings = sp.GetRequiredService<IOptions<MongoDbSettings>>().Value;
    return client.GetDatabase(settings.DatabaseName);
});

// === Registrar Repositórios (Singleton para reutilizar conexão do MongoDB) ===
builder.Services.AddSingleton(typeof(IRepository<>), typeof(MongoRepository<>));
builder.Services.AddSingleton<IRecipeRepository, RecipeRepository>();
builder.Services.AddSingleton<IDietLogRepository, DietLogRepository>();

// === Registrar CQRS e Eventos de Domínio ===
builder.Services.AddSingleton<HomeSync.Api.Architecture.Events.DomainEventDispatcher>();
builder.Services.AddSingleton<HomeSync.Api.Architecture.Events.IDomainEventDispatcher>(sp => sp.GetRequiredService<HomeSync.Api.Architecture.Events.DomainEventDispatcher>());
builder.Services.AddHostedService(sp => sp.GetRequiredService<HomeSync.Api.Architecture.Events.DomainEventDispatcher>());
builder.Services.AddSingleton<HomeSync.Api.Architecture.CQRS.IMediatorBus, HomeSync.Api.Architecture.CQRS.MediatorBus>();

// Handlers
builder.Services.AddScoped<HomeSync.Api.Architecture.Events.IDomainEventHandler<HomeSync.Api.DomainEvents.RecipeCookedEvent>, HomeSync.Api.DomainEvents.RecipeCookedEventHandler>();
builder.Services.AddScoped<HomeSync.Api.Architecture.CQRS.ICommandHandler<HomeSync.Api.Commands.CookRecipeCommand, List<string>>, HomeSync.Api.Commands.CookRecipeCommandHandler>();

// === Registrar Serviços (Singleton para reutilizar conexão do MongoDB) ===
builder.Services.AddMemoryCache();
builder.Services.AddHttpClient();
builder.Services.AddScoped<IRecipeService, RecipeService>();
builder.Services.AddScoped<IPantryService, PantryService>();
builder.Services.AddScoped<IDietService, DietService>();
builder.Services.AddScoped<IMealPlanService, MealPlanService>();
builder.Services.AddSingleton<IProfileService, ProfileService>();
builder.Services.AddScoped<IShoppingService, ShoppingService>();
builder.Services.AddSingleton<IAuthService, AuthService>();
builder.Services.AddSingleton<ITokenService, TokenService>();
builder.Services.AddSingleton<ISystemLogService, SystemLogService>();
builder.Services.AddSingleton<UnitConverterService>();
builder.Services.AddScoped<IOcrSanitizerService, OcrSanitizerService>();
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
var key = Encoding.ASCII.GetBytes(secret);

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
        ValidateIssuer = false,
        ValidateAudience = false,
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

// === Configurar Índices e Auto-Seed do MongoDB ===
try
{
    var database = app.Services.GetRequiredService<IMongoDatabase>();
    var usersCollection = database.GetCollection<User>("users");
    await usersCollection.Indexes.CreateOneAsync(
        new CreateIndexModel<User>(
            Builders<User>.IndexKeys.Ascending(u => u.Email),
            new CreateIndexOptions { Unique = true, Background = true }
        )
    );

    var familiesCollection = database.GetCollection<Family>("families");
    await familiesCollection.Indexes.CreateOneAsync(
        new CreateIndexModel<Family>(
            Builders<Family>.IndexKeys.Ascending(f => f.FamilyCode),
            new CreateIndexOptions { Unique = true, Background = true }
        )
    );

    var recipesCollection = database.GetCollection<Recipe>("recipes");
    var recipeIndexKeys = Builders<Recipe>.IndexKeys
        .Text(r => r.Title)
        .Text(r => r.Tags)
        .Text(r => r.Category);
    await recipesCollection.Indexes.CreateOneAsync(
        new CreateIndexModel<Recipe>(recipeIndexKeys, new CreateIndexOptions { Background = true })
    );

    // Auto-seed do superadmin se ele não existir
    var cleanEmail = "lr_fernando@hotmail.com";
    var adminUser = await (await usersCollection.FindAsync(u => u.Email == cleanEmail)).FirstOrDefaultAsync();
    if (adminUser == null)
    {
        adminUser = new User
        {
            Email = cleanEmail,
            Name = "Admin",
            Role = "SystemAdmin",
            PasswordHash = HomeSync.Api.Helpers.PasswordHasher.HashPassword("85245613zaQ*"),
            AllowedTabs = new List<string> { "recipes", "shopping", "pantry", "diet", "dashboard" }
        };
        await usersCollection.InsertOneAsync(adminUser);
        Console.WriteLine($"[MongoDB Startup] Superadmin '{cleanEmail}' criado com sucesso.");
    }
}
catch (Exception ex)
{
    Console.WriteLine($"[MongoDB Startup] Aviso ao configurar banco de dados: {ex.Message}");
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
