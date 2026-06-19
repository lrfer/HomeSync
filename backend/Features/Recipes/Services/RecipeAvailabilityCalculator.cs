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

        var pantryDict = pantryItems.ToDictionary(p => p.Name.ToLowerInvariant(), p => p);
        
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

            if (pantryDict.TryGetValue(name, out var p) && p.Quantity >= ingredient.Quantity)
            {
                isMatched = true;
            }
            else
            {
                if (ingredient.Alternatives != null)
                {
                    isMatched = ingredient.Alternatives.Any(alt =>
                        pantryDict.TryGetValue(alt.Name.ToLowerInvariant(), out var ap) && ap.Quantity >= alt.Quantity);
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
