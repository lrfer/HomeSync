using FluentAssertions;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Features.Auth.Commands;
using HomeSync.Api.Features.Diet;
using HomeSync.Api.Features.Shopping;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services.Implementations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace HomeSync.Api.Tests.Integration;

/// <summary>
/// Cenários que o comitê apontou como sem cobertura:
/// <list type="bullet">
///   <item>migração de dados ao entrar na família COM colisão de índice único (tags, histórico);</item>
///   <item>família com DOIS membros usando o diário no mesmo dia (R23-D1);</item>
///   <item>o expurgo de tokens e do outbox contra Postgres real.</item>
/// </list>
/// </summary>
[Collection("Integration")]
public class TenancyAndMaintenanceIntegrationTests
{
    private readonly IntegrationTestFixture _fixture;

    public TenancyAndMaintenanceIntegrationTests(IntegrationTestFixture fixture)
    {
        _fixture = fixture;
    }

    private ServiceProvider Provider(string profileId, string? userId = null)
    {
        var sp = IntegrationServiceProvider.Build(_fixture, profileId, out var ctx);
        if (userId != null) ctx.Setup(x => x.UserId).Returns(userId);
        return sp;
    }

    private async Task<User> CriarUsuario(string rotulo)
    {
        await using var sp = Provider($"boot-{Guid.NewGuid()}");
        return await sp.GetRequiredService<IMediatorBus>().SendAsync(
            new CreateUserCommand($"{rotulo}-{Guid.NewGuid()}@test.com", rotulo, "Senha123!", null));
    }

    // ───────────────────────────────────────────────────────────────
    //  Migração ao entrar na família — colisão de índice único
    // ───────────────────────────────────────────────────────────────

    /// <summary>
    /// A pessoa solo e a família têm tags com o MESMO nome ("Mercado"). Re-carimbar o ProfileId
    /// sem mesclar estouraria IX_Tags_Profile_Scope_Name_Root. Esperado: a tag solo se funde na
    /// da casa, a subtag "Carne" passa a ficar debaixo do "Mercado" da casa, e o item, o registro
    /// de compra e o histórico acompanham o remapeamento.
    /// </summary>
    [Fact]
    public async Task EntrarNaFamilia_ComTagsEHistoricoColidindo_MesclaSemEstourarIndice()
    {
        var solo = await CriarUsuario("solo");
        var dono = await CriarUsuario("dono");

        Family familia;
        await using (var spDono = Provider($"boot-{Guid.NewGuid()}"))
        {
            familia = await spDono.GetRequiredService<IMediatorBus>()
                .SendAsync(new CreateFamilyCommand("Casa Colisão", dono.Id!));
        }

        // A casa já tem "Mercado" e um histórico de "leite".
        await using (var spCasa = Provider(familia.Id!, dono.Id))
        {
            await spCasa.GetRequiredService<IMediatorBus>().SendAsync(new CreateShoppingItemCommand(
                new ShoppingItem { Name = "sabão", Quantity = 1, Unit = "un" }, "Mercado"));
            using var scope = spCasa.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.PurchaseHistories.Add(new PurchaseHistory
            {
                Id = Guid.NewGuid().ToString(), ProfileId = familia.Id, Name = "leite",
                TimesBought = 3, LastBoughtAt = DateTime.UtcNow.AddDays(-10)
            });
            await db.SaveChangesAsync();
        }

        // A pessoa solo tem "Mercado/Carne", um registro de compra escopado em "Mercado" e
        // também um histórico de "leite".
        ShoppingItem itemSolo;
        string mercadoSoloId;
        await using (var spSolo = Provider(solo.Id!, solo.Id))
        {
            var bus = spSolo.GetRequiredService<IMediatorBus>();
            itemSolo = await bus.SendAsync(new CreateShoppingItemCommand(
                new ShoppingItem { Name = "picanha", Quantity = 1, Unit = "kg" }, "Mercado/Carne"));

            using var scope = spSolo.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            mercadoSoloId = (await db.Tags.SingleAsync(t => t.ProfileId == solo.Id && t.Name == "Mercado" && t.ParentId == null)).Id!;
            db.PurchaseRecords.Add(new PurchaseRecord
            {
                Id = Guid.NewGuid().ToString(), ProfileId = solo.Id, PurchasedAt = DateTime.UtcNow,
                ScopeTagId = mercadoSoloId, ScopeName = "Mercado", Items = new List<PurchaseRecordItem>()
            });
            db.PurchaseHistories.Add(new PurchaseHistory
            {
                Id = Guid.NewGuid().ToString(), ProfileId = solo.Id, Name = "leite",
                TimesBought = 2, LastBoughtAt = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
        }

        // Entra na família: não pode lançar violação de índice único.
        await using (var spSolo = Provider(solo.Id!, solo.Id))
        {
            (await spSolo.GetRequiredService<IMediatorBus>().SendAsync(new JoinFamilyCommand(solo.Id!, familia.FamilyCode)))
                .Should().BeTrue();
        }

        await using var spCheck = Provider(familia.Id!, dono.Id);
        using var check = spCheck.CreateScope();
        var ctx = check.ServiceProvider.GetRequiredService<AppDbContext>();

        var mercados = await ctx.Tags.AsNoTracking()
            .Where(t => t.ProfileId == familia.Id && t.Name == "Mercado" && t.ParentId == null).ToListAsync();
        mercados.Should().ContainSingle("as duas tags \"Mercado\" viraram uma");
        var mercadoCasa = mercados[0];

        var carne = await ctx.Tags.AsNoTracking().SingleAsync(t => t.ProfileId == familia.Id && t.Name == "Carne");
        carne.ParentId.Should().Be(mercadoCasa.Id, "a subtag foi re-parentada para o \"Mercado\" da casa");

        var item = await ctx.ShoppingItems.AsNoTracking().SingleAsync(s => s.Id == itemSolo.Id);
        item.ProfileId.Should().Be(familia.Id);
        item.TagId.Should().Be(carne.Id);

        var registro = await ctx.PurchaseRecords.AsNoTracking().SingleAsync(r => r.ProfileId == familia.Id && r.ScopeName == "Mercado");
        registro.ScopeTagId.Should().Be(mercadoCasa.Id, "o escopo apontava para a tag solo, que deixou de existir");

        var leite = await ctx.PurchaseHistories.AsNoTracking().Where(h => h.ProfileId == familia.Id && h.Name == "leite").ToListAsync();
        leite.Should().ContainSingle("histórico é único por (perfil, nome): os dois se somam");
        leite[0].TimesBought.Should().Be(5);

        (await ctx.Tags.AnyAsync(t => t.Id == mercadoSoloId)).Should().BeFalse("a duplicata solo foi removida");
    }

    // ───────────────────────────────────────────────────────────────
    //  R23-D1: diário é pessoal, mesmo dentro da família
    // ───────────────────────────────────────────────────────────────

    [Fact]
    public async Task DoisMembrosDaMesmaFamilia_TemDiariosSeparadosNoMesmoDia()
    {
        var familia = $"fam-{Guid.NewGuid()}";
        var ana = $"ana-{Guid.NewGuid()}";
        var bia = $"bia-{Guid.NewGuid()}";
        var hoje = DateTime.SpecifyKind(DateTime.UtcNow.Date, DateTimeKind.Utc);

        await using (var spAna = Provider(familia, ana))
        {
            await spAna.GetRequiredService<IMediatorBus>().SendAsync(new UpsertDietLogCommand(new DietLog
            {
                Date = hoje,
                Entries = new List<DietEntry> { new() { Title = "Café da Ana", Quantity = 1, Unit = "un", Macros = new Macros { Calories = 100 } } }
            }));
        }
        await using (var spBia = Provider(familia, bia))
        {
            await spBia.GetRequiredService<IMediatorBus>().SendAsync(new UpsertDietLogCommand(new DietLog
            {
                Date = hoje,
                Entries = new List<DietEntry> { new() { Title = "Café da Bia", Quantity = 1, Unit = "un", Macros = new Macros { Calories = 200 } } }
            }));
        }

        await using var spLeitura = Provider(familia, ana);
        var diarioAna = await spLeitura.GetRequiredService<IMediatorBus>().QueryAsync(new GetDietLogByDateQuery(hoje));

        diarioAna.Should().NotBeNull();
        diarioAna!.Entries.Should().ContainSingle().Which.Title.Should().Be("Café da Ana",
            "antes o escopo era o FamilyId e o diário da Bia sobrescrevia o da Ana");

        using var scope = spLeitura.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        (await db.DietLogs.CountAsync(d => d.ProfileId == ana || d.ProfileId == bia)).Should().Be(2);
        (await db.DietLogs.AnyAsync(d => d.ProfileId == familia)).Should().BeFalse("diário nunca é gravado na casa");
    }

    // ───────────────────────────────────────────────────────────────
    //  Expurgo de tokens e do outbox
    // ───────────────────────────────────────────────────────────────

    [Fact]
    public async Task Expurgo_RemoveMortos_PreservaVivosEDeadLetters()
    {
        var user = await CriarUsuario("expurgo");
        await using var sp = Provider(user.Id!, user.Id);
        var agora = DateTime.UtcNow;

        var refreshExpirado = Guid.NewGuid().ToString();
        var refreshRevogadoAntigo = Guid.NewGuid().ToString();
        var refreshRevogadoRecente = Guid.NewGuid().ToString(); // guardado p/ detecção de reuso
        var refreshValido = Guid.NewGuid().ToString();
        var resetUsado = Guid.NewGuid().ToString();
        var resetValido = Guid.NewGuid().ToString();
        var outboxAntigo = Guid.NewGuid();
        var outboxRecente = Guid.NewGuid();
        var outboxDeadLetter = Guid.NewGuid();

        using (var scope = sp.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            RefreshToken Rt(string id, DateTime exp, bool revoked, DateTime created) => new()
            {
                Id = id, UserId = user.Id!, Token = Guid.NewGuid().ToString("N"),
                ExpiresAt = exp, IsRevoked = revoked, CreatedAt = created
            };
            db.RefreshTokens.AddRange(
                Rt(refreshExpirado, agora.AddDays(-1), false, agora.AddDays(-31)),
                Rt(refreshRevogadoAntigo, agora.AddDays(10), true, agora.AddDays(-20)),
                Rt(refreshRevogadoRecente, agora.AddDays(29), true, agora.AddDays(-1)),
                Rt(refreshValido, agora.AddDays(29), false, agora.AddDays(-1)));
            db.PasswordResetTokens.AddRange(
                new PasswordResetToken { Id = resetUsado, UserId = user.Id!, TokenHash = Guid.NewGuid().ToString("N"), ExpiresAt = agora.AddMinutes(30), Used = true, CreatedAt = agora },
                new PasswordResetToken { Id = resetValido, UserId = user.Id!, TokenHash = Guid.NewGuid().ToString("N"), ExpiresAt = agora.AddMinutes(30), Used = false, CreatedAt = agora });
            db.OutboxMessages.AddRange(
                new() { Id = outboxAntigo, Type = "t", Payload = "{}", OccurredOn = agora.AddDays(-9), ProcessedAt = agora.AddDays(-8) },
                new() { Id = outboxRecente, Type = "t", Payload = "{}", OccurredOn = agora, ProcessedAt = agora },
                new() { Id = outboxDeadLetter, Type = "t", Payload = "{}", OccurredOn = agora.AddDays(-30), Attempts = 5 });
            await db.SaveChangesAsync();
        }

        var service = new ExpiredTokenCleanupService(
            sp.GetRequiredService<IServiceScopeFactory>(), NullLogger<ExpiredTokenCleanupService>.Instance);
        (await service.PurgeAsync(CancellationToken.None)).Should().BeTrue();

        using var read = sp.CreateScope();
        var ctx = read.ServiceProvider.GetRequiredService<AppDbContext>();
        var refresh = await ctx.RefreshTokens.Where(r => r.UserId == user.Id).Select(r => r.Id).ToListAsync();
        refresh.Should().BeEquivalentTo(new[] { refreshRevogadoRecente, refreshValido });

        var resets = await ctx.PasswordResetTokens.Where(r => r.UserId == user.Id).Select(r => r.Id).ToListAsync();
        resets.Should().BeEquivalentTo(new[] { resetValido });

        var outbox = await ctx.OutboxMessages
            .Where(m => m.Id == outboxAntigo || m.Id == outboxRecente || m.Id == outboxDeadLetter)
            .Select(m => m.Id).ToListAsync();
        outbox.Should().BeEquivalentTo(new[] { outboxRecente, outboxDeadLetter },
            "processada antiga sai; recente e dead-letter ficam (esta, para diagnóstico)");
    }
}
