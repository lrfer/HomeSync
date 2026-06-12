using System.Linq.Expressions;
using HomeSync.Api.Models;
using MongoDB.Driver;

namespace HomeSync.Api.Repositories;

public interface IRepository<T> where T : class, IDocument
{
    Task<List<T>> GetAllAsync();
    Task<List<T>> FindAsync(Expression<Func<T, bool>> filterExpression);
    Task<List<T>> FindAsync(FilterDefinition<T> filter);
    Task<List<T>> FindAsync(ISpecification<T> spec);
    Task<T?> FindOneAsync(Expression<Func<T, bool>> filterExpression);
    Task<T?> FindOneAsync(FilterDefinition<T> filter);
    Task<T?> FindOneAsync(ISpecification<T> spec);
    Task<T?> GetByIdAsync(string id);
    Task<T> CreateAsync(T document);
    Task CreateBatchAsync(IEnumerable<T> documents);
    Task UpdateAsync(string id, T document);
    Task UpdateOneAsync(FilterDefinition<T> filter, UpdateDefinition<T> update);
    Task DeleteAsync(string id);
    Task DeleteManyAsync(FilterDefinition<T> filter);
    Task DeleteManyAsync(Expression<Func<T, bool>> filterExpression);
    IMongoCollection<T> Collection { get; }
}
