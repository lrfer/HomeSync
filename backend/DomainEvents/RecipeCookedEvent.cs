using System;
using System.Collections.Generic;
using HomeSync.Api.Architecture.Events;
using HomeSync.Api.Models;

namespace HomeSync.Api.DomainEvents;

public class RecipeCookedEvent : IDomainEvent
{
    public string RecipeId { get; }
    public string RecipeTitle { get; }
    public int Servings { get; }
    public double Multiplier { get; }
    public string? ProfileId { get; }
    public string? UserId { get; }
    public string UserName { get; }
    public List<Ingredient> Ingredients { get; }
    public DateTime OccurredOn { get; init; }

    public RecipeCookedEvent(
        string recipeId,
        string recipeTitle,
        int servings,
        double multiplier,
        string? profileId,
        string? userId,
        string userName,
        List<Ingredient> ingredients)
    {
        RecipeId = recipeId;
        RecipeTitle = recipeTitle;
        Servings = servings;
        Multiplier = multiplier;
        ProfileId = profileId;
        UserId = userId;
        UserName = userName;
        Ingredients = ingredients;
        OccurredOn = DateTime.UtcNow;
    }
}
