using HomeSync.Api.Repositories;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;
using HomeSync.Api.Models;
using HomeSync.Api.Services;

namespace HomeSync.Api.Architecture;

public static class WebApplicationExtensions
{
    public static async Task InitializeDatabaseAsync(this WebApplication app)
    {
        int retries = 15;
        while (retries > 0)
        {
            try
            {
                using (var scope = app.Services.CreateScope())
                {
                    var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();

                    ConnectionMultiplexer? redis = null;
                    string lockToken = Guid.NewGuid().ToString();
                    bool acquired = false;

                    var redisConnString = configuration.GetConnectionString("Redis");
                    if (!string.IsNullOrEmpty(redisConnString))
                    {
                        // O lock distribuído serializa a migração entre réplicas (R2-D2).
                        // Falha do Redis NÃO pode impedir a inicialização do banco (PostgreSQL é a fonte da
                        // verdade e MigrateAsync é idempotente) → tratamos RedisException aqui e seguimos sem lock,
                        // em vez de deixá-la consumir as tentativas do retry de DB abaixo.
                        try
                        {
                            redis = await ConnectionMultiplexer.ConnectAsync(redisConnString);
                            var db = redis.GetDatabase();
                            // TTL do lock (R16-D1): 5 min cobre uma migração realista sem expirar no meio
                            // (o que permitiria outra réplica migrar em paralelo); ainda auto-libera em
                            // caso de crash da réplica que o detém. MigrateAsync é idempotente como rede de segurança.
                            var lockTtl = TimeSpan.FromMinutes(5);
                            // Espera o lock com limite finito (~60s) para não travar o boot indefinidamente.
                            int lockAttempts = 30;
                            while (lockAttempts-- > 0 &&
                                   !(acquired = await db.LockTakeAsync(CacheKeys.MigrationLock, lockToken, lockTtl)))
                            {
                                await Task.Delay(2000);
                            }
                            if (!acquired)
                                app.Logger.LogWarning("[PostgreSQL Startup] Lock de migração não adquirido a tempo; prosseguindo sem lock (MigrateAsync é idempotente).");
                        }
                        catch (RedisException ex)
                        {
                            app.Logger.LogWarning(ex, "[PostgreSQL Startup] Redis indisponível para o lock de migração; prosseguindo sem lock.");
                            redis?.Dispose();
                            redis = null;
                            acquired = false;
                        }
                    }

                    try
                    {
                        if (configuration.GetValue<bool>("RUN_EF_MIGRATIONS", true))
                        {
                            await dbContext.Database.MigrateAsync();
                        }

                        // Migrar TwoFactorSecret de texto claro para cifrado (idempotente).
                        var totpProtector = scope.ServiceProvider.GetRequiredService<ITotpSecretProtector>();
                        await MigrateTotpSecretsAsync(dbContext, totpProtector);

                        // Auto-seed do superadmin se ele não existir no PostgreSQL.
                        await EnsureAdminSeedAsync(dbContext, configuration, app.Logger);
                    }
                    finally
                    {
                        if (redis != null)
                        {
                            try
                            {
                                if (acquired)
                                    await redis.GetDatabase().LockReleaseAsync(CacheKeys.MigrationLock, lockToken);
                            }
                            catch (RedisException) { /* best-effort: lock expira sozinho pelo TTL */ }
                            redis.Dispose();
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
    }

    /// <summary>
    /// Migração one-time idempotente: re-cifra segredos TOTP que ainda estejam em texto claro.
    /// Um segredo já cifrado passa por <c>Unprotect</c> sem exceção → é deixado intacto; um texto
    /// claro lança na descriptografia → é cifrado. Retorna <c>true</c> se algo foi migrado.
    /// </summary>
    public static async Task<bool> MigrateTotpSecretsAsync(
        AppDbContext dbContext, ITotpSecretProtector protector, CancellationToken cancellationToken = default)
    {
        var usersWithTotp = await dbContext.Users
            .Where(u => u.TwoFactorSecret != null)
            .ToListAsync(cancellationToken);

        bool anyMigrated = false;
        foreach (var u in usersWithTotp)
        {
            try { protector.Unprotect(u.TwoFactorSecret!); }
            catch
            {
                u.TwoFactorSecret = protector.Protect(u.TwoFactorSecret!);
                anyMigrated = true;
            }
        }

        if (anyMigrated)
            await dbContext.SaveChangesAsync(cancellationToken);

        return anyMigrated;
    }

    /// <summary>
    /// Cria o superadmin a partir de <c>AdminSeed:Email</c>/<c>AdminSeed:Password</c> se ainda não
    /// existir. Idempotente: se o e-mail já existe (ou o seed não está configurado), não faz nada.
    /// Retorna <c>true</c> apenas quando um novo usuário é criado.
    /// </summary>
    public static async Task<bool> EnsureAdminSeedAsync(
        AppDbContext dbContext, IConfiguration configuration, ILogger logger, CancellationToken cancellationToken = default)
    {
        var adminSeedEmail = configuration["AdminSeed:Email"];
        var adminSeedPassword = configuration["AdminSeed:Password"];
        if (string.IsNullOrEmpty(adminSeedEmail) || string.IsNullOrEmpty(adminSeedPassword))
            return false;

        var cleanEmail = adminSeedEmail.ToLowerInvariant().Trim();
        var adminUser = await dbContext.Users.FirstOrDefaultAsync(u => u.Email == cleanEmail, cancellationToken);
        if (adminUser != null)
        {
            logger.LogInformation("[PostgreSQL Startup] Banco de dados PostgreSQL inicializado e populado com sucesso.");
            return false;
        }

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
        await dbContext.SaveChangesAsync(cancellationToken);
        logger.LogInformation("[PostgreSQL Startup] Superadmin '{Email}' criado com sucesso.", cleanEmail);
        return true;
    }
}
