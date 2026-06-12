using HomeSync.Api.Models;
using MongoDB.Driver;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace HomeSync.Api.Repositories;

public class RecipeRepository : MongoRepository<Recipe>, IRecipeRepository
{
    public RecipeRepository(IMongoDatabase database) : base(database)
    {
    }

    public async Task<List<Recipe>> SearchByProfileAsync(string query, string? profileId)
    {
        var textFilter = Builders<Recipe>.Filter.Text(query);
        var filter = !string.IsNullOrEmpty(profileId)
            ? textFilter & Builders<Recipe>.Filter.Eq(r => r.ProfileId, profileId)
            : textFilter;
        return await FindAsync(filter);
    }

    public async Task<List<Recipe>> GetByCategoryAndProfileAsync(string category, string? profileId)
    {
        var categoryFilter = Builders<Recipe>.Filter.Eq(r => r.Category, category);
        var filter = !string.IsNullOrEmpty(profileId)
            ? categoryFilter & Builders<Recipe>.Filter.Eq(r => r.ProfileId, profileId)
            : categoryFilter;
        return await FindAsync(filter);
    }

    public async Task<List<Recipe>> GetByTagsAndProfileAsync(List<string> tags, string? profileId)
    {
        var tagsFilter = Builders<Recipe>.Filter.AnyIn(r => r.Tags, tags);
        var filter = !string.IsNullOrEmpty(profileId)
            ? tagsFilter & Builders<Recipe>.Filter.Eq(r => r.ProfileId, profileId)
            : tagsFilter;
        return await FindAsync(filter);
    }
}
