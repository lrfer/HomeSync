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

// === Controllers e Swagger ===
builder.Services.AddControllers(options =>
{
    options.Filters.Add<ValidationFilterAttribute>();
});
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new()
    {
        Title = "Chef Minimalista API",
        Version = "v1",
        Description = "API do Livro de Receitas com suporte a Dispensa, Dieta e Planejamento Semanal."
    });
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

// === Configurar Índices do MongoDB ===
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
}
catch (Exception ex)
{
    Console.WriteLine($"[MongoDB Startup] Aviso ao criar índices: {ex.Message}");
}

// === Middleware de Erros Global ===
app.UseMiddleware<GlobalExceptionMiddleware>();

// === Swagger (disponível em todos os ambientes) ===
app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "Chef Minimalista API v1");
    c.RoutePrefix = "swagger";
});

// === CORS ===
app.UseCors("AllowFrontend");

app.UseRateLimiter();

app.UseAuthentication();
app.UseAuthorization();

// === Permission Middleware ===
app.UseMiddleware<PermissionMiddleware>();

app.MapControllers();

// === Mapear SignalR Hubs ===
app.MapHub<SyncHub>("/api/sync-hub");

app.Run();
