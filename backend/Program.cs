using HomeSync.Api.Architecture;
using HomeSync.Api.Middleware;
using HomeSync.Api.Services;
using HomeSync.Api.Services.Implementations;
using HomeSync.Api.Repositories;
using HomeSync.Api.Hubs;
using HomeSync.Api.Filters;
using FluentValidation;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using HomeSync.Api.Models;
using Swashbuckle.AspNetCore.SwaggerGen;
using Microsoft.OpenApi.Models;
using Scalar.AspNetCore;
using Microsoft.EntityFrameworkCore;


var builder = WebApplication.CreateBuilder(args);

// === Add Density Config JSON ===
builder.Configuration.AddJsonFile("density_mappings.json", optional: true, reloadOnChange: true);

// === HomeSync Services Registration ===
builder.Services
    .AddHomeSyncDatabase(builder.Configuration)
    .AddHomeSyncRepositories()
    .AddHomeSyncCqrs()
    .AddHomeSyncServices(builder.Configuration)
    .AddHomeSyncAuthentication(builder.Configuration, builder.Environment.IsDevelopment())
    .AddHomeSyncAuthorization();


// === AutoMapper & FluentValidation ===
builder.Services.AddAutoMapper(cfg => {}, typeof(Program));
builder.Services.AddValidatorsFromAssemblyContaining<Program>();

// === SignalR ===
builder.Services.AddSignalR();

// === Rate Limiting ===
// R20-T1: PARTICIONADO por IP do cliente. Antes eram janelas GLOBAIS (AddFixedWindowLimiter):
// um único atacante com 10 req/min estourava o orçamento compartilhado e derrubava o login/refresh
// de TODOS os usuários (DoS de auth) — e brute-force por conta não era limitado individualmente.
static string ClientPartitionKey(HttpContext httpContext) =>
    httpContext.Connection.RemoteIpAddress?.ToString()
    ?? httpContext.Request.Headers["X-Forwarded-For"].FirstOrDefault()
    ?? "unknown";

builder.Services.AddRateLimiter(options =>
{
    options.AddPolicy("LoginPolicy", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(ClientPartitionKey(httpContext), _ => new FixedWindowRateLimiterOptions
        {
            Window = TimeSpan.FromMinutes(1),
            PermitLimit = 10,
            QueueLimit = 0,
            QueueProcessingOrder = QueueProcessingOrder.OldestFirst
        }));
    options.AddPolicy("LogsClientPolicy", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(ClientPartitionKey(httpContext), _ => new FixedWindowRateLimiterOptions
        {
            Window = TimeSpan.FromMinutes(1),
            PermitLimit = 20,
            QueueLimit = 0,
            QueueProcessingOrder = QueueProcessingOrder.OldestFirst
        }));
    // R21-T2: nutrição (lookup-nutrition/crowdsource) escreve no catálogo GLOBAL compartilhado e
    // amplifica chamadas externas ao OpenFoodFacts — limita por IP para evitar poluição do catálogo
    // e o IP do servidor ser bloqueado pelo OFF.
    options.AddPolicy("NutritionPolicy", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(ClientPartitionKey(httpContext), _ => new FixedWindowRateLimiterOptions
        {
            Window = TimeSpan.FromMinutes(1),
            PermitLimit = 60,
            QueueLimit = 0,
            QueueProcessingOrder = QueueProcessingOrder.OldestFirst
        }));
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
});

// === Controllers e OpenAPI ===
builder.Services.AddControllers(options =>
{
    options.Filters.Add<ValidationFilterAttribute>();
    options.Filters.Add<HomeSync.Api.Architecture.Filters.ETagAttribute>();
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
                  .WithExposedHeaders("ETag")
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
                  .WithExposedHeaders("ETag")
                  .AllowCredentials();
        }
    });
});

var app = builder.Build();

// === Forwarded Headers (reverse proxy / load balancer) ===
// Atrás de um proxy, recupera o IP real do cliente (X-Forwarded-For) e o esquema original
// (X-Forwarded-Proto). Sem isto o rate-limit PARTICIONADO por IP (R20-T1) e o HSTS colapsam,
// pois RemoteIpAddress vira o IP do proxy. KnownProxies/Networks são limpos: só é seguro
// porque em produção a API é acessível SOMENTE via o proxy confiável (nunca exposta direto).
var forwardedOptions = new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
};
forwardedOptions.KnownIPNetworks.Clear();
forwardedOptions.KnownProxies.Clear();
app.UseForwardedHeaders(forwardedOptions);

// === Inicializar PostgreSQL ===
await app.InitializeDatabaseAsync();

// === Middleware de Erros Global ===
app.UseMiddleware<GlobalExceptionMiddleware>();

// === HSTS (apenas produção) ===
// Instrui o navegador a só falar HTTPS. TLS é terminado no proxy à frente; não usamos
// UseHttpsRedirection para não arriscar loop de redirect quando o backend escuta HTTP interno.
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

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

// === OpenAPI/Scalar — SOMENTE em desenvolvimento ===
// Em produção não expomos a documentação/superfície completa da API (info disclosure).
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.MapScalarApiReference(options =>
    {
        // Ensina o Scalar a procurar o JSON gerado pelo Swashbuckle
        options.WithOpenApiRoutePattern("/swagger/v1/swagger.json");
    });
}

app.Run();
