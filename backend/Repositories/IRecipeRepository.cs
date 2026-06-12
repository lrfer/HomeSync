using HomeSync.Api.Models;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace HomeSync.Api.Repositories;

public interface IRecipeRepository : IRepository<Recipe>
{
    Task<List<Recipe>> SearchByProfileAsync(string query, string? profileId);
    Task<List<Recipe>> GetByCategoryAndProfileAsync(string category, string? profileId);
    Task<List<Recipe>> GetByTagsAndProfileAsync(List<string> tags, string? profileId);
}
