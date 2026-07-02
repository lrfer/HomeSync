using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using HomeSync.Api.Architecture;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace HomeSync.Api.Tests.Architecture;

public class WebApplicationBootstrapTests
{
    private static DbContextOptions<AppDbContext> NewOptions()
        => new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

    // Protector fake: valores prefixados com "enc:" são "cifrados" (Unprotect remove o prefixo);
    // qualquer outra coisa é "texto claro" e lança na descriptografia.
    private static ITotpSecretProtector FakeProtector()
    {
        var mock = new Mock<ITotpSecretProtector>();
        mock.Setup(p => p.Protect(It.IsAny<string>())).Returns<string>(s => "enc:" + s);
        mock.Setup(p => p.Unprotect(It.Is<string>(s => s.StartsWith("enc:")))).Returns<string>(s => s.Substring(4));
        mock.Setup(p => p.Unprotect(It.Is<string>(s => !s.StartsWith("enc:")))).Throws(new FormatException("não cifrado"));
        return mock.Object;
    }

    private static IConfiguration Config(params (string Key, string Value)[] pairs)
        => new ConfigurationBuilder()
            .AddInMemoryCollection(pairs.ToDictionary(p => p.Key, p => (string?)p.Value))
            .Build();

    // ---- MigrateTotpSecretsAsync ----

    [Fact]
    public async Task MigrateTotpSecrets_ReCifraTextoClaro_ERetornaTrue()
    {
        var opts = NewOptions();
        using (var seed = new AppDbContext(opts))
        {
            seed.Users.Add(new User { Id = "u1", Email = "a@x.com", Name = "A", TwoFactorSecret = "SEGREDO_CLARO" });
            await seed.SaveChangesAsync();
        }

        bool migrated;
        using (var ctx = new AppDbContext(opts))
        {
            migrated = await WebApplicationExtensions.MigrateTotpSecretsAsync(ctx, FakeProtector());
        }

        migrated.Should().BeTrue();
        using var assert = new AppDbContext(opts);
        var user = await assert.Users.FirstAsync(u => u.Id == "u1");
        user.TwoFactorSecret.Should().Be("enc:SEGREDO_CLARO");
    }

    [Fact]
    public async Task MigrateTotpSecrets_JaCifrado_NaoTocaERetornaFalse()
    {
        var opts = NewOptions();
        using (var seed = new AppDbContext(opts))
        {
            seed.Users.Add(new User { Id = "u1", Email = "a@x.com", Name = "A", TwoFactorSecret = "enc:JA_CIFRADO" });
            await seed.SaveChangesAsync();
        }

        bool migrated;
        using (var ctx = new AppDbContext(opts))
        {
            migrated = await WebApplicationExtensions.MigrateTotpSecretsAsync(ctx, FakeProtector());
        }

        migrated.Should().BeFalse();
        using var assert = new AppDbContext(opts);
        var user = await assert.Users.FirstAsync(u => u.Id == "u1");
        user.TwoFactorSecret.Should().Be("enc:JA_CIFRADO");
    }

    [Fact]
    public async Task MigrateTotpSecrets_SemSegredos_RetornaFalse()
    {
        var opts = NewOptions();
        using (var seed = new AppDbContext(opts))
        {
            seed.Users.Add(new User { Id = "u1", Email = "a@x.com", Name = "A", TwoFactorSecret = null });
            await seed.SaveChangesAsync();
        }

        using var ctx = new AppDbContext(opts);
        var migrated = await WebApplicationExtensions.MigrateTotpSecretsAsync(ctx, FakeProtector());
        migrated.Should().BeFalse();
    }

    // ---- EnsureAdminSeedAsync ----

    [Fact]
    public async Task EnsureAdminSeed_SemConfig_NaoCriaERetornaFalse()
    {
        var opts = NewOptions();
        using var ctx = new AppDbContext(opts);

        var created = await WebApplicationExtensions.EnsureAdminSeedAsync(ctx, Config(), NullLogger.Instance);

        created.Should().BeFalse();
        (await ctx.Users.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task EnsureAdminSeed_UsuarioAusente_CriaSuperAdminERetornaTrue()
    {
        var opts = NewOptions();
        var config = Config(("AdminSeed:Email", "  Admin@HomeSync.COM "), ("AdminSeed:Password", "s3nh4-forte"));

        bool created;
        using (var ctx = new AppDbContext(opts))
        {
            created = await WebApplicationExtensions.EnsureAdminSeedAsync(ctx, config, NullLogger.Instance);
        }

        created.Should().BeTrue();
        using var assert = new AppDbContext(opts);
        var admin = await assert.Users.SingleAsync();
        admin.Email.Should().Be("admin@homesync.com"); // normalizado (lower + trim)
        admin.Role.Should().Be(Roles.SystemAdmin);
        admin.PasswordHash.Should().NotBeNullOrEmpty();
        admin.PasswordHash.Should().NotBe("s3nh4-forte"); // hasheada, não em claro
        admin.AllowedTabs.Should().Contain(AllowedTabs.Dashboard);
    }

    [Fact]
    public async Task EnsureAdminSeed_UsuarioExistente_NaoDuplicaERetornaFalse()
    {
        var opts = NewOptions();
        using (var seed = new AppDbContext(opts))
        {
            seed.Users.Add(new User { Id = "u1", Email = "admin@homesync.com", Name = "Existente", Role = Roles.SystemAdmin });
            await seed.SaveChangesAsync();
        }

        var config = Config(("AdminSeed:Email", "admin@homesync.com"), ("AdminSeed:Password", "qualquer"));

        bool created;
        using (var ctx = new AppDbContext(opts))
        {
            created = await WebApplicationExtensions.EnsureAdminSeedAsync(ctx, config, NullLogger.Instance);
        }

        created.Should().BeFalse();
        using var assert = new AppDbContext(opts);
        (await assert.Users.CountAsync()).Should().Be(1);
    }
}
