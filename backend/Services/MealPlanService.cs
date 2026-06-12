using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.DTOs.Responses;
using MongoDB.Driver;

namespace HomeSync.Api.Services;

/// <summary>
/// Serviço CRUD para o planejador semanal de refeições.
/// </summary>
public class MealPlanService : IMealPlanService
{
    private readonly IRepository<MealPlan> _mealPlanRepository;
    private readonly IUserContext _userContext;
    private readonly IRecipeService _recipeService;
    private readonly IPantryService _pantryService;
    private readonly IIAService _iaService;

    public MealPlanService(
        IRepository<MealPlan> mealPlanRepository, 
        IUserContext userContext,
        IRecipeService recipeService,
        IPantryService pantryService,
        IIAService iaService)
    {
        _mealPlanRepository = mealPlanRepository;
        _userContext = userContext;
        _recipeService = recipeService;
        _pantryService = pantryService;
        _iaService = iaService;
    }

    public async Task<MealPlan?> GetByWeekAsync(DateTime weekStart)
    {
        var profileId = _userContext.ActiveProfileId;
        var start = weekStart.Date;
        var end = start.AddDays(7);
        var dateFilter = Builders<MealPlan>.Filter.Gte(m => m.WeekStartDate, start)
            & Builders<MealPlan>.Filter.Lt(m => m.WeekStartDate, end);
        var filter = !string.IsNullOrEmpty(profileId)
            ? dateFilter & Builders<MealPlan>.Filter.Eq(m => m.ProfileId, profileId)
            : dateFilter;
        return await _mealPlanRepository.FindOneAsync(filter);
    }

    public async Task<MealPlan> UpsertAsync(MealPlan plan)
    {
        var profileId = _userContext.ActiveProfileId;
        plan.ProfileId = profileId;
        var start = plan.WeekStartDate.Date;
        var end = start.AddDays(7);
        var filter = Builders<MealPlan>.Filter.Gte(m => m.WeekStartDate, start)
            & Builders<MealPlan>.Filter.Lt(m => m.WeekStartDate, end);

        if (!string.IsNullOrEmpty(profileId))
            filter &= Builders<MealPlan>.Filter.Eq(m => m.ProfileId, profileId);

        var existing = await _mealPlanRepository.FindOneAsync(filter);
        if (existing != null)
        {
            plan.Id = existing.Id;
            await _mealPlanRepository.UpdateAsync(existing.Id!, plan);
        }
        else
        {
            plan.CreatedAt = DateTime.UtcNow;
            await _mealPlanRepository.CreateAsync(plan);
        }
        return plan;
    }

    public async Task DeleteAsync(string id) =>
        await _mealPlanRepository.DeleteAsync(id);

    public async Task<MealPlan> GenerateAiPlanAsync(DateTime weekStart)
    {
        var recipes = await _recipeService.GetAllAsync();
        var pantry = await _pantryService.GetAllAsync();
        var generatedPlan = await _iaService.GenerateWeeklyMealPlanAsync(recipes, pantry, weekStart);
        return await UpsertAsync(generatedPlan);
    }

    public async Task<List<ShoppingListPredictionDto>> GenerateShoppingListAsync(DateTime weekStart)
    {
        var plan = await GetByWeekAsync(weekStart);
        if (plan is null)
        {
            throw new Exceptions.NotFoundException("Não há um plano de refeições cadastrado para esta semana. Crie ou agende refeições no quadro semanal primeiro para poder gerar a lista de compras!");
        }

        var pantryItems = await _pantryService.GetAllAsync();
        var pantryDict = pantryItems.ToDictionary(p => p.Name.ToLowerInvariant(), p => p);

        var needed = new Dictionary<string, (double Quantity, string Unit)>();
        foreach (var entry in plan.Entries)
        {
            var recipe = await _recipeService.GetByIdAsync(entry.RecipeId);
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
