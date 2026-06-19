using HomeSync.Api.Models;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace HomeSync.Api.Repositories.Interfaces;

public interface IRecipeRepository : IRepository<Recipe>
{
    Task<List<Recipe>> SearchByProfileAsync(string query, string? profileId, CancellationToken cancellationToken = default);
    Task<List<Recipe>> GetByCategoryAndProfileAsync(string category, string? profileId, CancellationToken cancellationToken = default);
    Task<List<Recipe>> GetByTagsAndProfileAsync(List<string> tags, string? profileId, CancellationToken cancellationToken = default);
}
