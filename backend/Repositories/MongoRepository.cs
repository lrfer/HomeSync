using System.Linq.Expressions;
using HomeSync.Api.Models;
using HomeSync.Api.Settings;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace HomeSync.Api.Repositories;

public class MongoRepository<T> : IRepository<T> where T : class, IDocument
{
    protected readonly IMongoCollection<T> _collection;

    public MongoRepository(IMongoDatabase database)
    {
        var collectionName = GetCollectionName(typeof(T).Name);
        _collection = database.GetCollection<T>(collectionName);
    }

    public IMongoCollection<T> Collection => _collection;

    private static string GetCollectionName(string typeName) => typeName switch
    {
        "User" => "users",
        "Family" => "families",
        "PantryItem" => "pantry",
        "DietLog" => "dietLogs",
        "MealPlan" => "mealPlans",
        "UserProfile" => "profiles",
        "Recipe" => "recipes",
        "ShoppingItem" => "shoppingItems",
        _ => typeName.ToLowerInvariant() + "s"
    };

    public async Task<List<T>> GetAllAsync() =>
        await _collection.Find(Builders<T>.Filter.Empty).ToListAsync();

    public async Task<List<T>> FindAsync(Expression<Func<T, bool>> filterExpression) =>
        await _collection.Find(filterExpression).ToListAsync();

    public async Task<List<T>> FindAsync(FilterDefinition<T> filter) =>
        await _collection.Find(filter).ToListAsync();

    public async Task<List<T>> FindAsync(ISpecification<T> spec) =>
        await _collection.Find(spec.Criteria).ToListAsync();

    public async Task<T?> FindOneAsync(Expression<Func<T, bool>> filterExpression) =>
        await _collection.Find(filterExpression).FirstOrDefaultAsync();

    public async Task<T?> FindOneAsync(FilterDefinition<T> filter) =>
        await _collection.Find(filter).FirstOrDefaultAsync();

    public async Task<T?> FindOneAsync(ISpecification<T> spec) =>
        await _collection.Find(spec.Criteria).FirstOrDefaultAsync();

    public async Task<T?> GetByIdAsync(string id) =>
        await _collection.Find(doc => doc.Id == id).FirstOrDefaultAsync();

    public async Task<T> CreateAsync(T document)
    {
        await _collection.InsertOneAsync(document);
        return document;
    }

    public async Task CreateBatchAsync(IEnumerable<T> documents)
    {
        if (documents != null && documents.Any())
        {
            await _collection.InsertManyAsync(documents);
        }
    }

    public async Task UpdateAsync(string id, T document)
    {
        var currentVersion = document.Version;
        document.Version++;
        var result = await _collection.ReplaceOneAsync(
            doc => doc.Id == id && doc.Version == currentVersion,
            document
        );
        if (result.MatchedCount == 0)
        {
            document.Version = currentVersion; // Restaura a versão anterior
            throw new InvalidOperationException("Erro de concorrência: O registro foi modificado ou excluído por outro usuário.");
        }
    }


    public async Task UpdateOneAsync(FilterDefinition<T> filter, UpdateDefinition<T> update) =>
        await _collection.UpdateOneAsync(filter, update);

    public async Task DeleteAsync(string id) =>
        await _collection.DeleteOneAsync(doc => doc.Id == id);

    public async Task DeleteManyAsync(FilterDefinition<T> filter) =>
        await _collection.DeleteManyAsync(filter);

    public async Task DeleteManyAsync(Expression<Func<T, bool>> filterExpression) =>
        await _collection.DeleteManyAsync(filterExpression);
}
