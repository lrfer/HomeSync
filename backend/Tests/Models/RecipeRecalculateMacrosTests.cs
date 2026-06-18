using FluentAssertions;
using HomeSync.Api.Models;

namespace HomeSync.Api.Tests.Domain;

public class RecipeRecalculateMacrosTests
{
    private static Ingredient MakeIngredient(string name, double qty, double cals, double proteins, double carbs, double fats) =>
        new()
        {
            Name = name,
            Quantity = qty,
            MacrosPer100 = new Macros { Calories = cals, Proteins = proteins, Carbs = carbs, Fats = fats }
        };

    [Fact]
    public void RecalculateMacros_SemIngredientes_DefineZerosEMarcaUpdatedAt()
    {
        var recipe = new Recipe();
        var antes = DateTime.UtcNow;

        recipe.RecalculateMacrosFromIngredients();

        recipe.Macros.Should().NotBeNull();
        recipe.Macros!.Calories.Should().Be(0);
        recipe.Macros.Proteins.Should().Be(0);
        recipe.Macros.Carbs.Should().Be(0);
        recipe.Macros.Fats.Should().Be(0);
        recipe.UpdatedAt.Should().BeOnOrAfter(antes);
    }

    [Fact]
    public void RecalculateMacros_UmIngrediente100g_UsaMacrosDiretosPor100()
    {
        var recipe = new Recipe
        {
            Ingredients = { MakeIngredient("frango", 100, 165, 31, 0, 3.6) }
        };

        recipe.RecalculateMacrosFromIngredients();

        recipe.Macros!.Calories.Should().BeApproximately(165, 0.001);
        recipe.Macros.Proteins.Should().BeApproximately(31, 0.001);
        recipe.Macros.Carbs.Should().BeApproximately(0, 0.001);
        recipe.Macros.Fats.Should().BeApproximately(3.6, 0.001);
    }

    [Fact]
    public void RecalculateMacros_EscalaPorQuantidade_200g()
    {
        var recipe = new Recipe
        {
            Ingredients = { MakeIngredient("arroz", 200, 130, 2.7, 28, 0.3) }
        };

        recipe.RecalculateMacrosFromIngredients();

        recipe.Macros!.Calories.Should().BeApproximately(260, 0.001); // 130 * 2
        recipe.Macros.Carbs.Should().BeApproximately(56, 0.001);      // 28 * 2
    }

    [Fact]
    public void RecalculateMacros_SomaMultiplosIngredientes()
    {
        var recipe = new Recipe
        {
            Ingredients =
            {
                MakeIngredient("ovo",   100, 155, 13, 1.1, 11),
                MakeIngredient("leite", 100, 42,  3.4, 5,  1)
            }
        };

        recipe.RecalculateMacrosFromIngredients();

        recipe.Macros!.Calories.Should().BeApproximately(197, 0.001);   // 155 + 42
        recipe.Macros.Proteins.Should().BeApproximately(16.4, 0.001);   // 13 + 3.4
    }

    [Fact]
    public void RecalculateMacros_IngredienteSemMacrosPer100_EIgnorado()
    {
        var recipe = new Recipe
        {
            Ingredients =
            {
                new Ingredient { Name = "sal", Quantity = 5 }, // MacrosPer100 = null
                MakeIngredient("açúcar", 50, 400, 0, 100, 0)
            }
        };

        recipe.RecalculateMacrosFromIngredients();

        recipe.Macros!.Calories.Should().BeApproximately(200, 0.001); // só açúcar (400 * 0.5)
    }

    [Fact]
    public void RecalculateMacros_AtualizaUpdatedAt()
    {
        var recipe = new Recipe { UpdatedAt = DateTime.UtcNow.AddDays(-1) };
        var antes = DateTime.UtcNow;

        recipe.RecalculateMacrosFromIngredients();

        recipe.UpdatedAt.Should().BeOnOrAfter(antes);
    }

    [Fact]
    public void RecalculateMacros_SobrescreveMacrosAnteriores()
    {
        var recipe = new Recipe
        {
            Macros = new Macros { Calories = 9999, Proteins = 9999 },
            Ingredients = { MakeIngredient("cenoura", 100, 41, 0.9, 10, 0.2) }
        };

        recipe.RecalculateMacrosFromIngredients();

        recipe.Macros!.Calories.Should().BeApproximately(41, 0.001);
        recipe.Macros.Proteins.Should().BeApproximately(0.9, 0.001);
    }
}
