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
// NOTA PARA BANCOS EXISTENTES (criados com EnsureCreated):
// Execute este SQL antes de implantar para marcar a migration como já aplicada:
// INSERT INTO "__EFMigrationsHistory" ("MigrationId","ProductVersion") VALUES ('20260617185743_InitialCreate','10.0.9');
int retries = 15;
while (retries > 0)
{
    try
    {
        using (var scope = app.Services.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            if (builder.Configuration.GetValue<bool>("RUN_EF_MIGRATIONS", true))
            {
                await dbContext.Database.MigrateAsync();
            }

            // Migrar TwoFactorSecret de texto claro para cifrado (one-time, idempotente)
            var totpProtector = scope.ServiceProvider.GetRequiredService<ITotpSecretProtector>();
            var usersWithTotp = await dbContext.Users
                .Where(u => u.TwoFactorSecret != null)
                .ToListAsync();
            bool anyMigrated = false;
            foreach (var u in usersWithTotp)
            {
                try { totpProtector.Unprotect(u.TwoFactorSecret!); }
                catch
                {
                    // segredo em texto claro → cifrar agora
                    u.TwoFactorSecret = totpProtector.Protect(u.TwoFactorSecret!);
                    anyMigrated = true;
                }
            }
            if (anyMigrated)
                await dbContext.SaveChangesAsync();

            // Auto-seed do superadmin se ele não existir no PostgreSQL
            var adminSeedEmail = builder.Configuration["AdminSeed:Email"];
            var adminSeedPassword = builder.Configuration["AdminSeed:Password"];
            if (!string.IsNullOrEmpty(adminSeedEmail) && !string.IsNullOrEmpty(adminSeedPassword))
            {
                var cleanEmail = adminSeedEmail.ToLowerInvariant().Trim();
                var adminUser = await dbContext.Users.FirstOrDefaultAsync(u => u.Email == cleanEmail);
                if (adminUser == null)
                {
                    adminUser = new User
                    {
                        Id = Guid.NewGuid().ToString(),
                        Email = cleanEmail,
                        Name = "Admin",
                        Role = Roles.SystemAdmin,
                        PasswordHash = HomeSync.Api.Helpers.PasswordHasher.HashPassword(adminSeedPassword),
                        AllowedTabs = new List<string> { AllowedTabs.Recipes, AllowedTabs.Shopping, AllowedTabs.Pantry, AllowedTabs.Diet, AllowedTabs.Dashboard, AllowedTabs.RemoveMember }
                    };
                    dbContext.Users.Add(adminUser);
                    await dbContext.SaveChangesAsync();
                    app.Logger.LogInformation("[PostgreSQL Startup] Superadmin '{Email}' criado com sucesso.", cleanEmail);
                }
                else
                {
                    app.Logger.LogInformation("[PostgreSQL Startup] Banco de dados PostgreSQL inicializado e populado com sucesso.");
                }
            }
        }
        break;
    }
    catch (Exception ex)
    {
        retries--;
        app.Logger.LogWarning(ex, "[PostgreSQL Startup] Erro ao configurar banco de dados PostgreSQL (tentativas restantes: {Retries}).", retries);
        if (retries == 0)
        {
            app.Logger.LogCritical("[PostgreSQL Startup] Falha crítica: não foi possível inicializar o banco de dados após todas as tentativas.");
            throw;
        }
        await Task.Delay(2000);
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
