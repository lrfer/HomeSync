using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.DTOs.Responses;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;

namespace HomeSync.Api.Features.MealPlan;

// --- Queries ---

public record GetMealPlanByWeekQuery(DateTime WeekStart) : IQuery<Models.MealPlan?>;

public record GenerateMealPlanShoppingListQuery(DateTime WeekStart) : IQuery<List<ShoppingListPredictionDto>>;

// --- Handlers ---

public class GetMealPlanByWeekQueryHandler : IQueryHandler<GetMealPlanByWeekQuery, Models.MealPlan?>
{
    private readonly IRepository<Models.MealPlan> _mealPlanRepository;
    private readonly IUserContext _userContext;

    public GetMealPlanByWeekQueryHandler(IRepository<Models.MealPlan> mealPlanRepository, IUserContext userContext)
    {
        _mealPlanRepository = mealPlanRepository;
        _userContext = userContext;
    }

    public async Task<Models.MealPlan?> HandleAsync(GetMealPlanByWeekQuery query, CancellationToken cancellationToken = default)
    {
        var profileId = _userContext.ActiveProfileId;
        var start = DateTime.SpecifyKind(query.WeekStart.Date, DateTimeKind.Utc);
        var end = DateTime.SpecifyKind(start.AddDays(7), DateTimeKind.Utc);
        return await _mealPlanRepository.FindOneAsync(m => 
            m.WeekStartDate >= start && 
            m.WeekStartDate < end && 
            (string.IsNullOrEmpty(profileId) || m.ProfileId == profileId));
    }
}

public class GenerateMealPlanShoppingListQueryHandler : IQueryHandler<GenerateMealPlanShoppingListQuery, List<ShoppingListPredictionDto>>
{
    private readonly IMediatorBus _mediator;
    private readonly IRepository<Models.MealPlan> _mealPlanRepository;
    private readonly IUserContext _userContext;

    public GenerateMealPlanShoppingListQueryHandler(
        IMediatorBus mediator,
        IRepository<Models.MealPlan> mealPlanRepository,
        IUserContext userContext)
    {
        _mediator = mediator;
        _mealPlanRepository = mealPlanRepository;
        _userContext = userContext;
    }

    public async Task<List<ShoppingListPredictionDto>> HandleAsync(GenerateMealPlanShoppingListQuery query, CancellationToken cancellationToken = default)
    {
        var profileId = _userContext.ActiveProfileId;
        var start = DateTime.SpecifyKind(query.WeekStart.Date, DateTimeKind.Utc);
        var end = DateTime.SpecifyKind(start.AddDays(7), DateTimeKind.Utc);
        var plan = await _mealPlanRepository.FindOneAsync(m => 
            m.WeekStartDate >= start && 
            m.WeekStartDate < end && 
            (string.IsNullOrEmpty(profileId) || m.ProfileId == profileId));

        if (plan is null)
        {
            throw new Exceptions.NotFoundException("Não há um plano de refeições cadastrado para esta semana. Crie ou agende refeições no quadro semanal primeiro para poder gerar a lista de compras!");
        }

        var pantryItems = await _mediator.QueryAsync(new Pantry.GetPantryItemsQuery(), cancellationToken);
        var pantryDict = pantryItems.ToDictionary(p => p.Name.ToLowerInvariant(), p => p);

        var needed = new Dictionary<string, (double Quantity, string Unit)>();
        foreach (var entry in plan.Entries)
        {
            var recipe = await _mediator.QueryAsync(new Recipes.GetRecipeByIdQuery(entry.RecipeId), cancellationToken);
            if (recipe is null) continue;

            var multiplier = (double)entry.Servings / Math.Max(recipe.Servings, 1);
            foreach (var ing in recipe.Ingredients)
            {
                var name = ing.Name.ToLowerInvariant();
                var qty = ing.Quantity * multiplier;
                if (needed.ContainsKey(name))
                    needed[name] = (needed[name].Quantity + qty, ing.Unit);
                else
                    needed[name] = (qty, ing.Unit);
            }
        }

        var shoppingList = needed
            .Select(kvp =>
            {
                var name = kvp.Key;
                var required = kvp.Value.Quantity;
                var unit = kvp.Value.Unit;

                double inStock = 0;
                double unitPrice = 0;

                if (pantryDict.TryGetValue(name, out var pantryItem))
                {
                    inStock = pantryItem.Quantity;
                    if (pantryItem.Price.HasValue && pantryItem.Quantity > 0)
                    {
                        unitPrice = pantryItem.Price.Value / pantryItem.Quantity;
                    }
                }

                var toBuy = Math.Max(0, required - inStock);
                var estimatedCost = toBuy * unitPrice;

                return new ShoppingListPredictionDto
                {
                    Name = name,
                    Needed = toBuy,
                    Unit = unit,
                    Required = required,
                    InStock = inStock,
                    EstimatedCost = estimatedCost
                };
            })
            .Where(item => item.Needed > 0)
            .ToList();

        return shoppingList;
    }
}
