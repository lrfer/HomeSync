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

    public RecipeService(IRecipeRepository recipeRepository, IUserContext userContext)
    {
        _recipeRepository = recipeRepository;
        _userContext = userContext;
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
}
