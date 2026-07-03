using FluentAssertions;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;

namespace HomeSync.Api.Tests.Integration;

[Collection("Integration")]
public class PantryIntegrationTests
{
    private readonly IntegrationTestFixture _fixture;

    public PantryIntegrationTests(IntegrationTestFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task CreateAsync_WithValidItem_PersistsToDatabase()
    {
        await using var ctx = _fixture.CreateDbContext();
        var repo = new SqlRepository<PantryItem>(ctx);

        var item = new PantryItem { Name = "Arroz", Quantity = 1000, Unit = "g", ProfileId = "profile-pantry-create" };
        var result = await repo.CreateAsync(item);
        await ctx.SaveChangesAsync();

        result.Id.Should().NotBeNullOrEmpty();
        var saved = await repo.GetByIdAsync(result.Id!);
        saved.Should().NotBeNull();
        saved!.Name.Should().Be("Arroz");
        saved.Quantity.Should().Be(1000);
        saved.Unit.Should().Be("g");
    }

    [Fact]
    public async Task FindAsync_FiltersByProfileId()
    {
        await using var ctx = _fixture.CreateDbContext();
        var repo = new SqlRepository<PantryItem>(ctx);

        var profileA = $"profile-pantry-{Guid.NewGuid()}";
        var profileB = $"profile-pantry-{Guid.NewGuid()}";
        await repo.CreateAsync(new PantryItem { Name = "Item A1", Quantity = 1, Unit = "un", ProfileId = profileA });
        await repo.CreateAsync(new PantryItem { Name = "Item A2", Quantity = 2, Unit = "kg", ProfileId = profileA });
        await repo.CreateAsync(new PantryItem { Name = "Item B1", Quantity = 3, Unit = "L", ProfileId = profileB });
        await ctx.SaveChangesAsync();

        var results = await repo.FindAsync(p => p.ProfileId == profileA);

        results.Should().HaveCount(2);
        results.Should().OnlyContain(p => p.ProfileId == profileA);
    }

    [Fact]
    public async Task UpdateAsync_ChangesQuantityAndUnit()
    {
        await using var ctx = _fixture.CreateDbContext();
        var repo = new SqlRepository<PantryItem>(ctx);

        var item = new PantryItem { Name = "Feijão", Quantity = 500, Unit = "g", ProfileId = "profile-pantry-upd" };
        await repo.CreateAsync(item);
        await ctx.SaveChangesAsync();

        var existing = await repo.GetByIdAsync(item.Id!);
        existing!.Quantity = 300;
        existing.Unit = "kg";
        existing.UpdatedAt = DateTime.UtcNow;
        repo.Update(existing.Id!, existing);
        await ctx.SaveChangesAsync();

        var updated = await repo.GetByIdAsync(item.Id!);
        updated!.Quantity.Should().Be(300);
        updated.Unit.Should().Be("kg");
    }

    [Fact]
    public async Task UpdateAsync_AposGetByIdAsync_ComNovaInstancia_NaoLancaIdentityConflict()
    {
        // Garante que o fix do SqlRepository funciona para todos os tipos,
        // não só ShoppingItem. Padrão: GetByIdAsync rastreia a entidade,
        // depois UpdateAsync recebe um objeto diferente com o mesmo Id.
        await using var ctx = _fixture.CreateDbContext();
        var repo = new SqlRepository<PantryItem>(ctx);

        var original = await repo.CreateAsync(new PantryItem
        {
            Name = "Azeite",
            Quantity = 500,
            Unit = "ml",
            ProfileId = "profile-pantry-conflict",
        });
        await ctx.SaveChangesAsync();

        var existing = await repo.GetByIdAsync(original.Id!);
        existing.Should().NotBeNull();

        var dtoMapped = new PantryItem
        {
            Id = original.Id,
            Name = "Azeite",
            Quantity = 250,
            Unit = "ml",
            ProfileId = "profile-pantry-conflict",
        };

        var act = () => { repo.Update(dtoMapped.Id!, dtoMapped); return Task.CompletedTask; };
        await act.Should().NotThrowAsync();
        await ctx.SaveChangesAsync();

        var saved = await repo.GetByIdAsync(original.Id!);
        saved!.Quantity.Should().Be(250);
    }

    [Fact]
    public async Task DeleteAsync_RemovesItemFromDatabase()
    {
        await using var ctx = _fixture.CreateDbContext();
        var repo = new SqlRepository<PantryItem>(ctx);

        var item = new PantryItem { Name = "Leite", Quantity = 1, Unit = "L", ProfileId = "profile-pantry-del" };
        await repo.CreateAsync(item);
        var id = item.Id!;
        await ctx.SaveChangesAsync();

        await repo.DeleteAsync(id);
        await ctx.SaveChangesAsync();

        var deleted = await repo.GetByIdAsync(id);
        deleted.Should().BeNull();
    }

    [Fact]
    public async Task DeleteManyAsync_RemovesOnlyMatchingItems()
    {
        await using var ctx = _fixture.CreateDbContext();
        var repo = new SqlRepository<PantryItem>(ctx);

        var targetProfile = $"profile-pantry-clear-{Guid.NewGuid()}";
        var otherProfile = $"profile-pantry-other-{Guid.NewGuid()}";

        var item1 = await repo.CreateAsync(new PantryItem { Name = "Ovo", Quantity = 12, Unit = "un", ProfileId = targetProfile });
        var item2 = await repo.CreateAsync(new PantryItem { Name = "Pão", Quantity = 1, Unit = "un", ProfileId = targetProfile });
        var keep = await repo.CreateAsync(new PantryItem { Name = "Sal", Quantity = 500, Unit = "g", ProfileId = otherProfile });
        await ctx.SaveChangesAsync();

        await repo.DeleteManyAsync(p => p.ProfileId == targetProfile);
        await ctx.SaveChangesAsync();

        (await repo.GetByIdAsync(item1.Id!)).Should().BeNull();
        (await repo.GetByIdAsync(item2.Id!)).Should().BeNull();
        (await repo.GetByIdAsync(keep.Id!)).Should().NotBeNull();
    }

    [Fact]
    public async Task PantryItem_WithMacrosPer100_PersistsJsonColumn()
    {
        await using var ctx = _fixture.CreateDbContext();
        var repo = new SqlRepository<PantryItem>(ctx);

        var item = new PantryItem
        {
            Name = "Peito de Frango",
            Quantity = 500,
            Unit = "g",
            ProfileId = "profile-macros",
            MacrosPer100 = new Macros { Calories = 159, Proteins = 32.0, Carbs = 0, Fats = 2.5 },
            IsGenericMacros = false
        };
        await repo.CreateAsync(item);
        await ctx.SaveChangesAsync();

        var saved = await repo.GetByIdAsync(item.Id!);
        saved!.MacrosPer100.Should().NotBeNull();
        saved.MacrosPer100!.Proteins.Should().Be(32.0);
        saved.MacrosPer100.Calories.Should().Be(159);
        saved.IsGenericMacros.Should().BeFalse();
    }
}
