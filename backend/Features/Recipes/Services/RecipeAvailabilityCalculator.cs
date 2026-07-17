using System;
using System.Collections.Generic;
using System.Linq;
using HomeSync.Api.Models;

namespace HomeSync.Api.Features.Recipes.Services;

public interface IRecipeAvailabilityCalculator
{
    RecipeAvailabilityResult Calculate(Recipe recipe, IEnumerable<PantryItem> pantryItems);
}

public record RecipeAvailabilityResult(bool IsExactMatch, bool IsPartialMatch, double MatchPercentage, int UrgencyScore);

public class RecipeAvailabilityCalculator : IRecipeAvailabilityCalculator
{
    public RecipeAvailabilityResult Calculate(Recipe recipe, IEnumerable<PantryItem> pantryItems)
    {
        if (recipe.Ingredients == null || recipe.Ingredients.Count == 0)
        {
            return new RecipeAvailabilityResult(true, true, 100.0, 0);
        }

        // Agrupa por nome somando quantidades: dois itens de dispensa com o mesmo nome
        // (ex.: "Arroz" cadastrado duas vezes, ou "Leite"/"leite") faziam o ToDictionary lançar
        // ArgumentException e derrubar TODO o GET /recipes/available com 500. Não há índice único
        // em PantryItem(ProfileId, Name), então a colisão é trivial em uso real.
        var pantryQtyByName = pantryItems
            .GroupBy(p => p.Name.ToLowerInvariant())
            .ToDictionary(g => g.Key, g => g.Sum(p => p.Quantity));

        var expiryThreshold = DateTime.UtcNow.AddDays(3);
        var expiringNames = pantryItems
            .Where(p => p.ExpirationDate.HasValue && p.ExpirationDate.Value <= expiryThreshold)
            .Select(p => p.Name.ToLowerInvariant())
            .ToHashSet();

        int matchedCount = 0;
        int urgencyScore = 0;

        foreach (var ingredient in recipe.Ingredients)
        {
            var name = ingredient.Name.ToLowerInvariant();
            bool isMatched = false;

            if (pantryQtyByName.TryGetValue(name, out var qty) && qty >= ingredient.Quantity)
            {
                isMatched = true;
            }
            else
            {
                if (ingredient.Alternatives != null)
                {
                    isMatched = ingredient.Alternatives.Any(alt =>
                        pantryQtyByName.TryGetValue(alt.Name.ToLowerInvariant(), out var aqty) && aqty >= alt.Quantity);
                }
            }

            if (isMatched)
            {
                matchedCount++;
            }

            bool isUrgent = expiringNames.Contains(name) || (ingredient.Alternatives?.Any(alt => expiringNames.Contains(alt.Name.ToLowerInvariant())) ?? false);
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
}
