using HomeSync.Api.Architecture;
using HomeSync.Api.Middleware;
using HomeSync.Api.Services;
using HomeSync.Api.Services.Implementations;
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
using Microsoft.EntityFrameworkCore;


var builder = WebApplication.CreateBuilder(args);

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
using HomeSync.Api.Middleware;
using HomeSync.Api.Services;
using HomeSync.Api.Services.Implementations;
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
using Microsoft.EntityFrameworkCore;


var builder = WebApplication.CreateBuilder(args);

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

// === Inicializar PostgreSQL ===
await app.InitializeDatabaseAsync();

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
