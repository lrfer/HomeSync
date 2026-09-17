using FluentAssertions;
using HomeSync.Api.Features.Recipes.Services;
using HomeSync.Api.Models;
using System;
using System.Collections.Generic;
using Xunit;

namespace HomeSync.Api.Tests.Features.Recipes.Services;

public class RecipeAvailabilityCalculatorTests
{
    private readonly RecipeAvailabilityCalculator _sut = new();

    private static Recipe MakeRecipe(params (string name, double qty)[] ingredients) =>
        new()
        {
            Id = Guid.NewGuid().ToString(),
            Title = "Test Recipe",
            Ingredients = ingredients.Select(i => new Ingredient { Name = i.name, Quantity = i.qty }).ToList()
        };

    private static PantryItem MakePantry(string name, double qty, DateTime? expiry = null) =>
        new() { Name = name, Quantity = qty, ExpirationDate = expiry };

    [Fact]
    public void Calculate_ExactMatch_WhenAllIngredientsAreAvailable_ReturnsTrueAnd100Percent()
    {
        var recipe = MakeRecipe(("ovo", 2), ("sal", 5));
        var pantry = new List<PantryItem> { MakePantry("ovo", 6), MakePantry("sal", 10) };

        var result = _sut.Calculate(recipe, pantry);

        result.IsExactMatch.Should().BeTrue();
        result.IsPartialMatch.Should().BeTrue();
        result.MatchPercentage.Should().Be(100);
    }

    [Fact]
    public void Calculate_NotExactMatch_WhenMissingIngredient_ReturnsFalseAndPartialPercentage()
    {
        var recipe = MakeRecipe(("ovo", 2), ("sal", 5));
        var pantry = new List<PantryItem> { MakePantry("ovo", 6) };

        var result = _sut.Calculate(recipe, pantry);

        result.IsExactMatch.Should().BeFalse();
        result.IsPartialMatch.Should().BeTrue();
        result.MatchPercentage.Should().Be(50); // 1 de 2 ingredientes
    }

    [Fact]
    public void Calculate_ExactMatch_WhenUsingAlternatives_ReturnsTrue()
    {
        var recipe = new Recipe
        {
            Id = "r1",
            Title = "Pão",
            Ingredients = new List<Ingredient>
            {
                new()
                {
                    Name = "manteiga",
                    Quantity = 50,
                    Alternatives = new List<AlternativeIngredient>
                    {
                        new() { Name = "margarina", Quantity = 50 }
                    }
                }
            }
        };

        var pantry = new List<PantryItem> { MakePantry("margarina", 100) };

        var result = _sut.Calculate(recipe, pantry);

        result.IsExactMatch.Should().BeTrue();
        result.MatchPercentage.Should().Be(100);
    }

    [Fact]
    public void Calculate_UrgencyScore_WhenExpiringWithin3Days_AddsScore()
    {
        var recipe = MakeRecipe(("leite", 100));
        var expiringDate = DateTime.UtcNow.AddDays(2);
        var pantry = new List<PantryItem> { MakePantry("leite", 200, expiringDate) };

        var result = _sut.Calculate(recipe, pantry);

        result.UrgencyScore.Should().BeGreaterThan(0);
    }

    [Fact]
    public void Calculate_UrgencyScore_WhenNotExpiring_ReturnsZero()
    {
        var recipe = MakeRecipe(("arroz", 100));
        var safeDate = DateTime.UtcNow.AddDays(10);
        var pantry = new List<PantryItem> { MakePantry("arroz", 500, safeDate) };

        var result = _sut.Calculate(recipe, pantry);

        result.UrgencyScore.Should().Be(0);
    }

    [Fact]
    public void Calculate_RecipeWithoutIngredients_Returns100PercentAndZeroUrgency()
    {
        var recipe = MakeRecipe();
        var pantry = new List<PantryItem>();

        var result = _sut.Calculate(recipe, pantry);

        result.IsExactMatch.Should().BeTrue();
        result.MatchPercentage.Should().Be(100);
        result.UrgencyScore.Should().Be(0);
    }

    [Fact]
    public void Calculate_ConverteUnidade_ReceitaEmGramasDispensaEmQuilos()
    {
        // 200 g pedidos com 1 kg em estoque: antes comparava 1 >= 200 e dizia "falta".
        var recipe = new Recipe
        {
            Id = "r1",
            Title = "Feijoada",
            Ingredients = new List<Ingredient> { new() { Name = "feijão", Quantity = 200, Unit = "g" } }
        };
        var pantry = new List<PantryItem> { new() { Name = "Feijão", Quantity = 1, Unit = "kg" } };

        var result = _sut.Calculate(recipe, pantry);

        result.IsExactMatch.Should().BeTrue();
    }

    [Fact]
    public void Calculate_ConverteUnidade_EstoqueInsuficienteAposConversao()
    {
        var recipe = new Recipe
        {
            Id = "r1",
            Title = "Bolo",
            Ingredients = new List<Ingredient> { new() { Name = "farinha", Quantity = 2, Unit = "kg" } }
        };
        var pantry = new List<PantryItem> { new() { Name = "farinha", Quantity = 500, Unit = "g" } };

        var result = _sut.Calculate(recipe, pantry);

        result.IsExactMatch.Should().BeFalse();
    }

    [Fact]
    public void Calculate_UnEUnidade_SaoAMesmaUnidade()
    {
        var recipe = new Recipe
        {
            Id = "r1",
            Title = "Omelete",
            Ingredients = new List<Ingredient> { new() { Name = "ovo", Quantity = 2, Unit = "unidade" } }
        };
        var pantry = new List<PantryItem> { new() { Name = "ovo", Quantity = 6, Unit = "un" } };

        _sut.Calculate(recipe, pantry).IsExactMatch.Should().BeTrue();
    }

    [Fact]
    public void Calculate_DuplicatePantryNames_DoesNotThrow_AndSumsQuantities()
    {
        // Regressão: dois itens de dispensa com o mesmo nome (colisão case-insensitive) faziam o
        // ToDictionary lançar ArgumentException → 500 em TODO o GET /recipes/available.
        var recipe = MakeRecipe(("arroz", 150));
        var pantry = new List<PantryItem>
        {
            MakePantry("Arroz", 100),
            MakePantry("arroz", 100),
        };

        var act = () => _sut.Calculate(recipe, pantry);

        act.Should().NotThrow();
        // 100 + 100 = 200 >= 150 → disponível (quantidades somadas)
        _sut.Calculate(recipe, pantry).IsExactMatch.Should().BeTrue();
    }
}
