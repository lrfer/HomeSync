using HomeSync.Api.Repositories;
using System;
using System.Collections.Generic;
using System.Linq;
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
                            // Espera o lock com limite finito (~60s) para não travar o boot indefinidamente.
                            int lockAttempts = 30;
                            while (lockAttempts-- > 0 &&
                                   !(acquired = await db.LockTakeAsync(CacheKeys.MigrationLock, lockToken, TimeSpan.FromSeconds(60))))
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

                        // Migrar TwoFactorSecret de texto claro para cifrado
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
                                u.TwoFactorSecret = totpProtector.Protect(u.TwoFactorSecret!);
                                anyMigrated = true;
                            }
                        }
                        if (anyMigrated)
                            await dbContext.SaveChangesAsync();

                        // Auto-seed do superadmin se ele não existir no PostgreSQL
                        var adminSeedEmail = configuration["AdminSeed:Email"];
                        var adminSeedPassword = configuration["AdminSeed:Password"];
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
}
