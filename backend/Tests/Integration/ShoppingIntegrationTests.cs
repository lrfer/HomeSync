using FluentAssertions;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;

namespace HomeSync.Api.Tests.Integration;

[Collection("Integration")]
public class ShoppingIntegrationTests
{
    private readonly IntegrationTestFixture _fixture;

    public ShoppingIntegrationTests(IntegrationTestFixture fixture)
    {
        _fixture = fixture;
    }

    // ──── Cenário do bug: GetByIdAsync + UpdateAsync com objeto diferente ────

    [Fact]
    public async Task UpdateAsync_AposGetByIdAsync_ComNovaInstancia_NaoLancaIdentityConflict()
    {
        // Reproduz exatamente o que o handler faz:
        // 1. GetByIdAsync carrega a entidade no tracker
        // 2. UpdateAsync recebe um OBJETO DIFERENTE com o mesmo Id (vindo do mapeamento do DTO)
        await using var ctx = _fixture.CreateDbContext();
        var repo = new SqlRepository<ShoppingItem>(ctx);

        var original = await repo.CreateAsync(new ShoppingItem
        {
            Name = "guarana mineiro",
            Quantity = 1,
            Unit = "un",
            ProfileId = "profile-shopping-conflict",
            IsChecked = false,
        });
        await ctx.SaveChangesAsync();

        // Simula o handler: carrega o existente no tracker
        var existing = await repo.GetByIdAsync(original.Id!);
        existing.Should().NotBeNull();

        // Simula o objeto mapeado do DTO (nova instância, mesmo Id)
        var dtoMapped = new ShoppingItem
        {
            Id = original.Id,
            Name = "guarana mineiro",
            Quantity = 1,
            Unit = "un",
            ProfileId = "profile-shopping-conflict",
            IsChecked = true,
        };

        // Antes do fix, isso lançava:
        // "The instance of entity type 'ShoppingItem' cannot be tracked because
        //  another instance with the same key value for {'Id'} is already being tracked."
        var act = () => { repo.Update(dtoMapped.Id!, dtoMapped); return Task.CompletedTask; };
        await act.Should().NotThrowAsync();
        await ctx.SaveChangesAsync();

        var saved = await repo.GetByIdAsync(original.Id!);
        saved!.IsChecked.Should().BeTrue();
    }

    // ──── CRUD básico ────

    [Fact]
    public async Task CreateAsync_PersisteTodosOsCampos()
    {
        await using var ctx = _fixture.CreateDbContext();
        var repo = new SqlRepository<ShoppingItem>(ctx);

        var item = new ShoppingItem
        {
            Name = "leite",
            Quantity = 2,
            Unit = "L",
            Price = 5.90m,
            IsChecked = false,
            Tags = ["laticínios"],
            ProfileId = "profile-shopping-create",
            ListName = "Geral",
        };

        var result = await repo.CreateAsync(item);
        await ctx.SaveChangesAsync();

        result.Id.Should().NotBeNullOrEmpty();
        var saved = await repo.GetByIdAsync(result.Id!);
        saved.Should().NotBeNull();
        saved!.Name.Should().Be("leite");
        saved.Quantity.Should().Be(2);
        saved.Unit.Should().Be("L");
        saved.Price.Should().Be(5.90m);
        saved.Tags.Should().ContainSingle(t => t == "laticínios");
        saved.ListName.Should().Be("Geral");
    }

    [Fact]
    public async Task UpdateAsync_MesmoPadraoDoPantry_AtualizaComMesmaInstancia()
    {
        await using var ctx = _fixture.CreateDbContext();
        var repo = new SqlRepository<ShoppingItem>(ctx);

        var item = await repo.CreateAsync(new ShoppingItem
        {
            Name = "pão",
            Quantity = 1,
            Unit = "un",
            ProfileId = "profile-shopping-upd-same",
        });
        await ctx.SaveChangesAsync();

        item.Quantity = 3;
        item.IsChecked = true;
        repo.Update(item.Id!, item);
        await ctx.SaveChangesAsync();

        var updated = await repo.GetByIdAsync(item.Id!);
        updated!.Quantity.Should().Be(3);
        updated.IsChecked.Should().BeTrue();
    }

    [Fact]
    public async Task FindAsync_FiltraPorProfileId()
    {
        await using var ctx = _fixture.CreateDbContext();
        var repo = new SqlRepository<ShoppingItem>(ctx);

        var profileA = $"profile-shopping-find-{Guid.NewGuid()}";
        var profileB = $"profile-shopping-find-{Guid.NewGuid()}";

        await repo.CreateAsync(new ShoppingItem { Name = "arroz", Quantity = 1, Unit = "kg", ProfileId = profileA });
        await repo.CreateAsync(new ShoppingItem { Name = "feijão", Quantity = 1, Unit = "kg", ProfileId = profileA });
        await repo.CreateAsync(new ShoppingItem { Name = "sal", Quantity = 1, Unit = "g", ProfileId = profileB });
        await ctx.SaveChangesAsync();

        var results = await repo.FindAsync(s => s.ProfileId == profileA);

        results.Should().HaveCount(2);
        results.Should().OnlyContain(s => s.ProfileId == profileA);
    }

    [Fact]
    public async Task DeleteAsync_RemoveItemDoBancoDeDados()
    {
        await using var ctx = _fixture.CreateDbContext();
        var repo = new SqlRepository<ShoppingItem>(ctx);

        var item = await repo.CreateAsync(new ShoppingItem
        {
            Name = "manteiga",
            Quantity = 1,
            Unit = "un",
            ProfileId = "profile-shopping-del",
        });
        await ctx.SaveChangesAsync();

        await repo.DeleteAsync(item.Id!);
        await ctx.SaveChangesAsync();

        var deleted = await repo.GetByIdAsync(item.Id!);
        deleted.Should().BeNull();
    }

    [Fact]
    public async Task DeleteManyAsync_RemoveApenasItensChecados()
    {
        await using var ctx = _fixture.CreateDbContext();
        var repo = new SqlRepository<ShoppingItem>(ctx);

        var profile = $"profile-shopping-clear-{Guid.NewGuid()}";

        var checked1 = await repo.CreateAsync(new ShoppingItem { Name = "iogurte", Quantity = 1, Unit = "un", ProfileId = profile, IsChecked = true });
        var checked2 = await repo.CreateAsync(new ShoppingItem { Name = "queijo", Quantity = 1, Unit = "un", ProfileId = profile, IsChecked = true });
        var pending = await repo.CreateAsync(new ShoppingItem { Name = "ovo", Quantity = 12, Unit = "un", ProfileId = profile, IsChecked = false });
        await ctx.SaveChangesAsync();

        await repo.DeleteManyAsync(s => s.ProfileId == profile && s.IsChecked);
        await ctx.SaveChangesAsync();

        (await repo.GetByIdAsync(checked1.Id!)).Should().BeNull();
        (await repo.GetByIdAsync(checked2.Id!)).Should().BeNull();
        (await repo.GetByIdAsync(pending.Id!)).Should().NotBeNull();
    }
}
