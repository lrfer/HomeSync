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
                        redis = ConnectionMultiplexer.Connect(redisConnString);
                        while (!(acquired = await redis.GetDatabase().LockTakeAsync("homesync_migration_lock", lockToken, TimeSpan.FromSeconds(60))))
                        {
                            await Task.Delay(2000);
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
                        if (acquired && redis != null)
                        {
                            await redis.GetDatabase().LockReleaseAsync("homesync_migration_lock", lockToken);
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
