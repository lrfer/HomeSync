using System;
using System.Collections.Generic;
using System.Linq;
using HomeSync.Api.Models;
using HomeSync.Api.Services;
using Microsoft.Extensions.Options;

namespace HomeSync.Api.Features.Recipes.Services;

public interface IRecipeAvailabilityCalculator
{
    RecipeAvailabilityResult Calculate(Recipe recipe, IEnumerable<PantryItem> pantryItems);
}

public record RecipeAvailabilityResult(bool IsExactMatch, bool IsPartialMatch, double MatchPercentage, int UrgencyScore);

public class RecipeAvailabilityCalculator : IRecipeAvailabilityCalculator
{
    private readonly IUnitConverterService _unitConverter;

    public RecipeAvailabilityCalculator(IUnitConverterService unitConverter)
    {
        _unitConverter = unitConverter;
    }

    /// <summary>Conversor padrão (densidades embutidas) — para testes e usos sem DI.</summary>
    public RecipeAvailabilityCalculator()
        : this(new UnitConverterService(Options.Create(new UnitConverterService.DensityConfig())))
    {
    }

    public RecipeAvailabilityResult Calculate(Recipe recipe, IEnumerable<PantryItem> pantryItems)
    {
        if (recipe.Ingredients == null || recipe.Ingredients.Count == 0)
        {
            return new RecipeAvailabilityResult(true, true, 100.0, 0);
        }

        // Agrupa por nome guardando (quantidade, unidade) de cada linha: dois itens de dispensa
        // com o mesmo nome ("Arroz"/"arroz") derrubavam o ToDictionary com 500; e a comparação
        // direta de quantidades ignorava a unidade (200 g pedidos × 1 kg em estoque = "falta").
        var pantryByName = pantryItems
            .GroupBy(p => Key(p.Name))
            .ToDictionary(g => g.Key, g => g.Select(p => (p.Quantity, p.Unit)).ToList());

        var expiryThreshold = DateTime.UtcNow.AddDays(3);
        var expiringNames = pantryItems
            .Where(p => p.ExpirationDate.HasValue && p.ExpirationDate.Value <= expiryThreshold)
            .Select(p => Key(p.Name))
            .ToHashSet();

        int matchedCount = 0;
        int urgencyScore = 0;

        foreach (var ingredient in recipe.Ingredients)
        {
            var name = Key(ingredient.Name);
            bool isMatched = HasEnough(pantryByName, ingredient.Name, ingredient.Quantity, ingredient.Unit);

            if (!isMatched && ingredient.Alternatives != null)
            {
                isMatched = ingredient.Alternatives.Any(alt => HasEnough(pantryByName, alt.Name, alt.Quantity, alt.Unit));
            }

            if (isMatched)
            {
                matchedCount++;
            }

            bool isUrgent = expiringNames.Contains(name) || (ingredient.Alternatives?.Any(alt => expiringNames.Contains(Key(alt.Name))) ?? false);
            if (isUrgent)
            {
                urgencyScore++;
            }
        }

        double matchPercentage = Math.Round((double)matchedCount / recipe.Ingredients.Count * 100, 1);
        bool isExactMatch = matchedCount == recipe.Ingredients.Count;
        bool isPartialMatch = matchedCount > 0;

        return new RecipeAvailabilityResult(isExactMatch, isPartialMatch, matchPercentage, urgencyScore);
    }

    private static string Key(string? name) => (name ?? string.Empty).Trim().ToLowerInvariant();

    private bool HasEnough(Dictionary<string, List<(double Quantity, string Unit)>> pantryByName, string name, double requiredQty, string requiredUnit)
    {
        if (!pantryByName.TryGetValue(Key(name), out var entries)) return false;

        double available = 0;
        foreach (var (quantity, unit) in entries)
        {
            if (SameUnit(unit, requiredUnit))
            {
                available += quantity;
                continue;
            }

            try
            {
                var converted = _unitConverter.Convert(name, quantity, unit ?? string.Empty, requiredUnit ?? string.Empty);
                available += double.IsFinite(converted) ? converted : 0;
            }
            catch
            {
                // Unidades incompatíveis: não conta.
            }
        }

        return available >= requiredQty;
    }

    private static bool SameUnit(string? a, string? b)
    {
        var x = (a ?? string.Empty).Trim().ToLowerInvariant();
        var y = (b ?? string.Empty).Trim().ToLowerInvariant();
        if (x == y) return true;
        // "un" (lista) e "unidade" (despensa/receita) são a mesma coisa.
        static bool IsUnit(string u) => u is "un" or "und" or "unid" or "unidade" or "unidades";
        return IsUnit(x) && IsUnit(y);
    }
}
