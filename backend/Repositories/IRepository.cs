using System.Linq.Expressions;
using HomeSync.Api.Models;

namespace HomeSync.Api.Repositories;

public interface IRepository<T> where T : class, IEntity
{
    Task<List<T>> GetAllAsync();
    Task<List<T>> FindAsync(Expression<Func<T, bool>> filterExpression);
    Task<List<T>> FindAsync(ISpecification<T> spec);
    Task<T?> FindOneAsync(Expression<Func<T, bool>> filterExpression);
    Task<T?> FindOneAsync(ISpecification<T> spec);
    Task<T?> GetByIdAsync(string id);
    Task<T> CreateAsync(T entity);
    Task CreateBatchAsync(IEnumerable<T> entities);
    Task UpdateAsync(string id, T entity);
    Task DeleteAsync(string id);
    Task DeleteManyAsync(Expression<Func<T, bool>> filterExpression);
}
