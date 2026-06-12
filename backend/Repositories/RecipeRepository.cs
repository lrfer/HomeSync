using HomeSync.Api.Models;
using HomeSync.Api.Settings;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace HomeSync.Api.Repositories;

public class RecipeRepository : MongoRepository<Recipe>, IRecipeRepository
{
    public RecipeRepository(IMongoDatabase database) : base(database)
    {
    }
}
