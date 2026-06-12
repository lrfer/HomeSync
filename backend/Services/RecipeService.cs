using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using MongoDB.Driver;

namespace HomeSync.Api.Services;

/// <summary>
/// Serviço CRUD para receitas no MongoDB.
/// </summary>
public class RecipeService : IRecipeService
{
    private readonly IRecipeRepository _recipeRepository;
    private readonly IUserContext _userContext;
    private readonly IPantryService _pantryService;
    private readonly IRepository<FamilyAuditLog> _auditLogRepository;
    private readonly UnitConverterService _unitConverterService;

    public RecipeService(
        IRecipeRepository recipeRepository, 
        IUserContext userContext,
        IPantryService pantryService,
        IRepository<FamilyAuditLog> auditLogRepository,
        UnitConverterService unitConverterService)
    {
        _recipeRepository = recipeRepository;
        _userContext = userContext;
        _pantryService = pantryService;
        _auditLogRepository = auditLogRepository;
        _unitConverterService = unitConverterService;
    }

    public async Task<List<Recipe>> GetAllAsync()
    {
        var profileId = _userContext.ActiveProfileId;
        var filter = !string.IsNullOrEmpty(profileId)
            ? Builders<Recipe>.Filter.Eq(r => r.ProfileId, profileId)
            : Builders<Recipe>.Filter.Empty;
        var items = await _recipeRepository.FindAsync(filter);
        return items.OrderByDescending(r => r.CreatedAt).ToList();
    }

    public async Task<Recipe?> GetByIdAsync(string id) =>
        await _recipeRepository.GetByIdAsync(id);

    public async Task<List<Recipe>> SearchAsync(string query)
    {
        var profileId = _userContext.ActiveProfileId;
        var textFilter = Builders<Recipe>.Filter.Text(query);
        var filter = !string.IsNullOrEmpty(profileId)
            ? textFilter & Builders<Recipe>.Filter.Eq(r => r.ProfileId, profileId)
            : textFilter;
        return await _recipeRepository.FindAsync(filter);
    }

    public async Task<List<Recipe>> GetByCategoryAsync(string category)
    {
        var profileId = _userContext.ActiveProfileId;
        var categoryFilter = Builders<Recipe>.Filter.Eq(r => r.Category, category);
        var filter = !string.IsNullOrEmpty(profileId)
            ? categoryFilter & Builders<Recipe>.Filter.Eq(r => r.ProfileId, profileId)
            : categoryFilter;
        return await _recipeRepository.FindAsync(filter);
    }

    public async Task<List<Recipe>> GetByTagsAsync(List<string> tags)
    {
        var profileId = _userContext.ActiveProfileId;
        var tagsFilter = Builders<Recipe>.Filter.AnyIn(r => r.Tags, tags);
        var filter = !string.IsNullOrEmpty(profileId)
            ? tagsFilter & Builders<Recipe>.Filter.Eq(r => r.ProfileId, profileId)
            : tagsFilter;
        return await _recipeRepository.FindAsync(filter);
    }

    /// <summary>
    /// Filtra receitas que podem ser feitas com os ingredientes disponíveis na dispensa.
    /// </summary>
    public async Task<List<Recipe>> GetByAvailableIngredientsAsync(
        List<PantryItem> pantryItems, bool exactMatch)
    {
        var allRecipes = await GetAllAsync();
        var pantryDict = pantryItems
            .ToDictionary(p => p.Name.ToLowerInvariant(), p => p);

        return allRecipes.Where(recipe =>
        {
            var matched = recipe.Ingredients.Count(ingredient =>
            {
                var name = ingredient.Name.ToLowerInvariant();
                // Checar ingrediente principal
                if (pantryDict.ContainsKey(name) && pantryDict[name].Quantity >= ingredient.Quantity)
                    return true;
                // Checar substitutos
                return ingredient.Alternatives.Any(alt =>
                    pantryDict.ContainsKey(alt.Name.ToLowerInvariant()) &&
                    pantryDict[alt.Name.ToLowerInvariant()].Quantity >= alt.Quantity);
            });

            return exactMatch
                ? matched == recipe.Ingredients.Count
                : matched > 0;
        }).ToList();
    }

    public async Task<Recipe> CreateAsync(Recipe recipe)
    {
        recipe.ProfileId = _userContext.ActiveProfileId;
        recipe.CreatedAt = DateTime.UtcNow;
        recipe.UpdatedAt = DateTime.UtcNow;
        await _recipeRepository.CreateAsync(recipe);
        return recipe;
    }

    public async Task UpdateAsync(string id, Recipe recipe)
    {
        recipe.ProfileId = _userContext.ActiveProfileId;
        recipe.UpdatedAt = DateTime.UtcNow;
        await _recipeRepository.UpdateAsync(id, recipe);
    }

    public async Task DeleteAsync(string id) =>
        await _recipeRepository.DeleteAsync(id);

    public async Task<List<string>> CookRecipeAsync(string id, int servings)
    {
        var recipe = await GetByIdAsync(id);
        if (recipe is null)
        {
            throw new Exceptions.NotFoundException("Receita não encontrada.");
        }

        var profileId = _userContext.ActiveProfileId;
        var pantryItems = await _pantryService.GetAllAsync();
        double multiplier = (double)servings / Math.Max(recipe.Servings, 1);
        var actionsLog = new List<string>();

        foreach (var ing in recipe.Ingredients)
        {
            var requiredQty = ing.Quantity * multiplier;
            var cleanIngName = ing.Name.ToLowerInvariant().Trim();

            var matchedItem = pantryItems.FirstOrDefault(p => p.Name.ToLowerInvariant().Trim() == cleanIngName)
                ?? pantryItems.FirstOrDefault(p => p.MatchPatterns != null && p.MatchPatterns.Any(pat => pat.ToLowerInvariant().Trim() == cleanIngName));

            if (matchedItem != null && matchedItem.Id != null)
            {
                double finalRequiredQty = requiredQty;
                if (!string.Equals(ing.Unit, matchedItem.Unit, StringComparison.OrdinalIgnoreCase))
                {
                    finalRequiredQty = _unitConverterService.Convert(ing.Name, requiredQty, ing.Unit, matchedItem.Unit);
                }

                double deductQty = Math.Min(matchedItem.Quantity, finalRequiredQty);
                if (deductQty > 0)
                {
                    await _pantryService.DeductQuantityAsync(matchedItem.Id, deductQty);
                    actionsLog.Add($"{deductQty} {matchedItem.Unit} de {matchedItem.Name}");
                }
            }
        }

        if (!string.IsNullOrEmpty(profileId))
        {
            string actionText = $"cozinhou a receita '{recipe.Title}' ({servings} porção/porções)";
            if (actionsLog.Count > 0)
            {
                actionText += $", dando baixa em: {string.Join(", ", actionsLog)}";
            }
            
            var actionUserId = _userContext.UserId;
            if (!string.IsNullOrEmpty(actionUserId))
            {
                var actionUserName = _userContext.UserName ?? _userContext.UserEmail ?? "Usuário";
                await _auditLogRepository.CreateAsync(new FamilyAuditLog
                {
                    FamilyId = profileId,
                    UserId = actionUserId,
                    UserName = actionUserName,
                    Action = actionText,
                    CreatedAt = DateTime.UtcNow
                });
            }
        }

        return actionsLog;
    }
}
