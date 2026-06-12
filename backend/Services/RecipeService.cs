using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Architecture.Events;
using HomeSync.Api.DomainEvents;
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
    private readonly IDomainEventDispatcher _domainEventDispatcher;

    public RecipeService(
        IRecipeRepository recipeRepository, 
        IUserContext userContext,
        IPantryService pantryService,
        IRepository<FamilyAuditLog> auditLogRepository,
        UnitConverterService unitConverterService,
        IDomainEventDispatcher domainEventDispatcher)
    {
        _recipeRepository = recipeRepository;
        _userContext = userContext;
        _pantryService = pantryService;
        _auditLogRepository = auditLogRepository;
        _unitConverterService = unitConverterService;
        _domainEventDispatcher = domainEventDispatcher;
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
        return await _recipeRepository.SearchByProfileAsync(query, profileId);
    }

    public async Task<List<Recipe>> GetByCategoryAsync(string category)
    {
        var profileId = _userContext.ActiveProfileId;
        return await _recipeRepository.GetByCategoryAndProfileAsync(category, profileId);
    }

    public async Task<List<Recipe>> GetByTagsAsync(List<string> tags)
    {
        var profileId = _userContext.ActiveProfileId;
        return await _recipeRepository.GetByTagsAndProfileAsync(tags, profileId);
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
        recipe.RecalculateMacrosFromIngredients();
        await _recipeRepository.CreateAsync(recipe);
        return recipe;
    }

    public async Task UpdateAsync(string id, Recipe recipe)
    {
        recipe.ProfileId = _userContext.ActiveProfileId;
        recipe.RecalculateMacrosFromIngredients();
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
        var userId = _userContext.UserId;
        var userName = _userContext.UserName ?? _userContext.UserEmail ?? "Usuário";

        double multiplier = (double)servings / Math.Max(recipe.Servings, 1);
        var actionsLog = new List<string>();

        // Gera o log de previsão de baixa imediatamente para o chamador
        foreach (var ing in recipe.Ingredients)
        {
            actionsLog.Add($"{ing.Quantity * multiplier} {ing.Unit} de {ing.Name}");
        }

        // Publica o evento de domínio para ser processado de forma assíncrona
        var domainEvent = new RecipeCookedEvent(
            recipe.Id!,
            recipe.Title,
            servings,
            multiplier,
            profileId,
            userId,
            userName,
            recipe.Ingredients
        );
        _domainEventDispatcher.Publish(domainEvent);

        return actionsLog;
    }
}
