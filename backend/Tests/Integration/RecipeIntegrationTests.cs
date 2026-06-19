using FluentAssertions;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;

namespace HomeSync.Api.Tests.Integration;

[Collection("Integration")]
public class RecipeIntegrationTests
{
    private readonly IntegrationTestFixture _fixture;

    public RecipeIntegrationTests(IntegrationTestFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task CreateAsync_WithIngredients_PersistsJsonColumns()
    {
        await using var ctx = _fixture.CreateDbContext();
        var repo = new SqlRepository<Recipe>(ctx);

        var recipe = new Recipe
        {
            Title = "Frango Grelhado",
            ProfileId = "profile-recipe-create",
            Servings = 2,
            PrepTime = 20,
            Ingredients = new List<Ingredient>
            {
                new() { Name = "frango", Quantity = 500, Unit = "g" },
                new() { Name = "azeite", Quantity = 2, Unit = "colher" }
            },
            Tags = new List<string> { "proteína", "fácil" },
            Steps = new List<string> { "Temperar o frango", "Grelhar por 10 min" }
        };

        var result = await repo.CreateAsync(recipe);
        await ctx.SaveChangesAsync();

        var saved = await repo.GetByIdAsync(result.Id!);
        saved.Should().NotBeNull();
        saved!.Ingredients.Should().HaveCount(2);
        saved.Ingredients[0].Name.Should().Be("frango");
        saved.Ingredients[1].Unit.Should().Be("colher");
        saved.Tags.Should().Contain("proteína");
        saved.Steps.Should().HaveCount(2);
        saved.Steps[0].Should().Be("Temperar o frango");
    }

    [Fact]
    public async Task CreateAsync_WithMacros_PersistsMacrosJsonColumn()
    {
        await using var ctx = _fixture.CreateDbContext();
        var repo = new SqlRepository<Recipe>(ctx);

        var recipe = new Recipe
        {
            Title = "Bolo de Cenoura",
            ProfileId = "profile-recipe-macros",
            Servings = 8,
            PrepTime = 45,
            Ingredients = new List<Ingredient>
            {
                new() { Name = "cenoura", Quantity = 300, Unit = "g", MacrosPer100 = new Macros { Calories = 34, Carbs = 8, Proteins = 0.9, Fats = 0.2 } }
            },
            Tags = new List<string> { "doce" },
            Steps = new List<string> { "Bater no liquidificador", "Assar por 40 min" },
            Macros = new Macros { Calories = 250, Carbs = 40, Proteins = 5, Fats = 8 }
        };
        await repo.CreateAsync(recipe);
        await ctx.SaveChangesAsync();

        recipe.RecalculateMacrosFromIngredients();
        await repo.UpdateAsync(recipe.Id!, recipe);
        await ctx.SaveChangesAsync();

        var saved = await repo.GetByIdAsync(recipe.Id!);
        saved!.Macros.Should().NotBeNull();
        saved.Macros!.Calories.Should().BeApproximately(34 * 3, 1);
    }

    [Fact]
    public async Task FindAsync_FiltersByProfileId()
    {
        await using var ctx = _fixture.CreateDbContext();
        var repo = new SqlRepository<Recipe>(ctx);

        var profileId = $"profile-recipes-{Guid.NewGuid()}";
        var otherProfile = $"profile-recipes-other-{Guid.NewGuid()}";

        await repo.CreateAsync(new Recipe { Title = "Receita A", ProfileId = profileId, Servings = 1, PrepTime = 10, Ingredients = [], Tags = [], Steps = [] });
        await repo.CreateAsync(new Recipe { Title = "Receita B", ProfileId = profileId, Servings = 2, PrepTime = 15, Ingredients = [], Tags = [], Steps = [] });
        await repo.CreateAsync(new Recipe { Title = "Receita Outra", ProfileId = otherProfile, Servings = 1, PrepTime = 5, Ingredients = [], Tags = [], Steps = [] });
        await ctx.SaveChangesAsync();

        var results = await repo.FindAsync(r => r.ProfileId == profileId);

        results.Should().HaveCount(2);
        results.Should().OnlyContain(r => r.ProfileId == profileId);
    }

    [Fact]
    public async Task UpdateAsync_ChangesTitle()
    {
        await using var ctx = _fixture.CreateDbContext();
        var repo = new SqlRepository<Recipe>(ctx);

        var recipe = new Recipe
        {
            Title = "Título Antigo",
            ProfileId = "profile-recipe-upd",
            Servings = 1,
            PrepTime = 5,
            Ingredients = [],
            Tags = [],
            Steps = []
        };
        await repo.CreateAsync(recipe);
        await ctx.SaveChangesAsync();

        recipe.Title = "Título Novo";
        recipe.UpdatedAt = DateTime.UtcNow;
        await repo.UpdateAsync(recipe.Id!, recipe);
        await ctx.SaveChangesAsync();

        var updated = await repo.GetByIdAsync(recipe.Id!);
        updated!.Title.Should().Be("Título Novo");
    }

    [Fact]
    public async Task DeleteAsync_RemovesRecipe()
    {
        await using var ctx = _fixture.CreateDbContext();
        var repo = new SqlRepository<Recipe>(ctx);

        var recipe = new Recipe
        {
            Title = "Para Deletar",
            ProfileId = "profile-recipe-del",
            Servings = 1,
            PrepTime = 5,
            Ingredients = [],
            Tags = [],
            Steps = []
        };
        await repo.CreateAsync(recipe);
        var id = recipe.Id!;
        await ctx.SaveChangesAsync();

        await repo.DeleteAsync(id);
        await ctx.SaveChangesAsync();

        (await repo.GetByIdAsync(id)).Should().BeNull();
    }
}
