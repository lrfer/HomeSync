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
// R23-A1: sem backplane, cada réplica tem seus próprios grupos em memória — o comprador conectado
// na réplica A não recebia a marcação feita na réplica B, e o tempo real (a funcionalidade central
// do app) quebrava assim que houvesse mais de uma instância. O resto do sistema já foi feito para
// réplicas (lock distribuído na migração); o SignalR era o que faltava. Sem Redis (dev/testes),
// segue em memória, que é o correto para uma instância só.
var signalR = builder.Services.AddSignalR();
var signalRRedis = builder.Configuration.GetConnectionString("Redis");
if (!string.IsNullOrEmpty(signalRRedis))
{
    signalR.AddStackExchangeRedis(signalRRedis, options =>
    {
        options.Configuration.ChannelPrefix = StackExchange.Redis.RedisChannel.Literal("HomeSync");
        options.Configuration.AbortOnConnectFail = false;
    });
}

// === Rate Limiting ===
// R20-T1: PARTICIONADO por IP do cliente. Antes eram janelas GLOBAIS (AddFixedWindowLimiter):
// um único atacante com 10 req/min estourava o orçamento compartilhado e derrubava o login/refresh
// de TODOS os usuários (DoS de auth) — e brute-force por conta não era limitado individualmente.
// R23-C3: tinha um fallback para o header X-Forwarded-For cru. Era código morto (RemoteIpAddress
// nunca é nulo numa conexão TCP) e perigoso se alcançado: o header vem do cliente e é forjável —
// trocá-lo a cada requisição daria um balde novo por requisição. O IP confiável já chega em
// RemoteIpAddress, resolvido pelo UseForwardedHeaders só para proxies conhecidos.
static string ClientPartitionKey(HttpContext httpContext) =>
    httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

static RateLimitPartition<string> FixedWindowByClient(HttpContext httpContext, int permitLimit, TimeSpan window) =>
    RateLimitPartition.GetFixedWindowLimiter(ClientPartitionKey(httpContext), _ => new FixedWindowRateLimiterOptions
    {
        Window = window,
        PermitLimit = permitLimit,
        QueueLimit = 0,
        QueueProcessingOrder = QueueProcessingOrder.OldestFirst
    });

builder.Services.AddRateLimiter(options =>
{
    // R22-T1: antes TODO endpoint de /auth dividia um único balde de 10/min por IP. Isso
    // misturava orçamentos com perfis de uso opostos: refresh/logout legítimos (vários por
    // sessão, várias abas) consumiam o mesmo saldo do brute-force de senha, então o usuário
    // honesto tomava 429 no refresh e era deslogado, enquanto 10 tentativas/min de senha
    // seguiam liberadas. Agora cada fluxo tem o seu, dimensionado pelo risco.

    // Adivinhação de senha/TOTP: o mais restrito.
    options.AddPolicy("LoginPolicy", httpContext => FixedWindowByClient(httpContext, 10, TimeSpan.FromMinutes(1)));

    // Criação de conta: anônima e sem convite — limita cadastro em massa.
    options.AddPolicy("RegisterPolicy", httpContext => FixedWindowByClient(httpContext, 5, TimeSpan.FromHours(1)));

    // Rotação de token: alto volume legítimo, risco baixo (exige refresh token válido).
    options.AddPolicy("TokenPolicy", httpContext => FixedWindowByClient(httpContext, 60, TimeSpan.FromMinutes(1)));

    // Recuperação de senha: cada acerto dispara um e-mail — limita uso como canhão de spam.
    options.AddPolicy("PasswordResetPolicy", httpContext => FixedWindowByClient(httpContext, 5, TimeSpan.FromMinutes(15)));

    // R22-T3: OCR é POST multimodal PAGO ao Gemini (com 3 retries). Sem limite, um membro
    // autenticado amplificava custo à vontade.
    options.AddPolicy("OcrPolicy", httpContext => FixedWindowByClient(httpContext, 12, TimeSpan.FromMinutes(1)));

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
                ?? Array.Empty<string>();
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

// R22-S10: confiar em QUALQUER origem (KnownProxies vazio) só é seguro se a API for inalcançável
// direto — mas o docker-compose base publica 5000:8080 e o próprio .prod.yml admite não conseguir
// remover essa porta. Exposta direto, X-Forwarded-For vira spoof livre e o rate-limit por IP cai.
// Agora a lista de proxies confiáveis vem da configuração; o modo "confia em todos" continua
// possível, mas precisa ser pedido explicitamente.
var trustedProxies = builder.Configuration.GetSection("ForwardedHeaders:KnownProxies").Get<string[]>() ?? Array.Empty<string>();
var trustedNetworks = builder.Configuration.GetSection("ForwardedHeaders:KnownNetworks").Get<string[]>() ?? Array.Empty<string>();
var trustAnyProxy = builder.Configuration.GetValue<bool>("ForwardedHeaders:TrustAnyProxy");

if (trustAnyProxy)
{
    forwardedOptions.KnownIPNetworks.Clear();
    forwardedOptions.KnownProxies.Clear();
}
else if (trustedProxies.Length > 0 || trustedNetworks.Length > 0)
{
    forwardedOptions.KnownIPNetworks.Clear();
    forwardedOptions.KnownProxies.Clear();
    foreach (var proxy in trustedProxies)
    {
        if (System.Net.IPAddress.TryParse(proxy, out var ip)) forwardedOptions.KnownProxies.Add(ip);
    }
    foreach (var network in trustedNetworks)
    {
        // Formato CIDR, ex.: "172.16.0.0/12" (rede padrão do Docker).
        var parts = network.Split('/', 2);
        if (parts.Length == 2 && System.Net.IPAddress.TryParse(parts[0], out var prefix) && int.TryParse(parts[1], out var length))
        {
            forwardedOptions.KnownIPNetworks.Add(new System.Net.IPNetwork(prefix, length));
        }
    }
}
// Sem configuração: mantém o default do ASP.NET (só loopback), que é o fail-closed.

app.UseForwardedHeaders(forwardedOptions);

// R22-S3: rede de segurança — atalho de auth de dev ligado fora de Development derruba o app
// na inicialização em vez de subir inseguro em silêncio.
app.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<HomeSync.Api.Architecture.Security.DevAuthOptions>>()
    .Value.ThrowIfEnabledOutsideDevelopment(app.Environment);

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

// Visível para os testes de integração que sobem a API inteira (WebApplicationFactory<Program>).
public partial class Program { }
