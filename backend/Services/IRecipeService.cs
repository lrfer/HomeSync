using System.Collections.Generic;
using System.Threading.Tasks;
using HomeSync.Api.Models;

namespace HomeSync.Api.Services;

public interface IRecipeService
{
    Task<List<Recipe>> GetAllAsync();
    Task<Recipe?> GetByIdAsync(string id);
    Task<List<Recipe>> SearchAsync(string query);
    Task<List<Recipe>> GetByCategoryAsync(string category);
    Task<List<Recipe>> GetByTagsAsync(List<string> tags);
    Task<List<Recipe>> GetByAvailableIngredientsAsync(List<PantryItem> pantryItems, bool exactMatch);
    Task<Recipe> CreateAsync(Recipe recipe);
    Task UpdateAsync(string id, Recipe recipe);
    Task DeleteAsync(string id);
    Task<List<string>> CookRecipeAsync(string id, int servings);
}
