using HomeSync.Api.Models;
using HomeSync.Api.Settings;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace HomeSync.Api.Repositories;

public class RecipeRepository : MongoRepository<Recipe>, IRecipeRepository
{
    public RecipeRepository(IMongoDatabase database) : base(database)
    {
        // Criar índices para busca eficiente
        var indexKeys = Builders<Recipe>.IndexKeys
            .Text(r => r.Title)
            .Text(r => r.Tags)
            .Text(r => r.Category);
        _collection.Indexes.CreateOne(new CreateIndexModel<Recipe>(indexKeys));
    }
}
