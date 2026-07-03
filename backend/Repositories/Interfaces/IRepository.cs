using System.Linq.Expressions;
using HomeSync.Api.Models;

namespace HomeSync.Api.Repositories.Interfaces;

public interface IRepository<T> where T : class, IEntity
{
    Task<List<T>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<List<T>> GetAllReadOnlyAsync(CancellationToken cancellationToken = default);
    Task<List<T>> FindAsync(Expression<Func<T, bool>> filterExpression, CancellationToken cancellationToken = default);
    Task<List<T>> FindReadOnlyAsync(Expression<Func<T, bool>> filterExpression, CancellationToken cancellationToken = default);
    Task<List<T>> FindAsync(ISpecification<T> spec, CancellationToken cancellationToken = default);
    Task<List<T>> FindReadOnlyAsync(ISpecification<T> spec, CancellationToken cancellationToken = default);
    Task<int> CountAsync(ISpecification<T> spec, CancellationToken cancellationToken = default);
    Task<T?> FindOneAsync(Expression<Func<T, bool>> filterExpression, CancellationToken cancellationToken = default);
    Task<T?> FindOneReadOnlyAsync(Expression<Func<T, bool>> filterExpression, CancellationToken cancellationToken = default);
    Task<T?> FindOneAsync(ISpecification<T> spec, CancellationToken cancellationToken = default);
    Task<T?> FindOneReadOnlyAsync(ISpecification<T> spec, CancellationToken cancellationToken = default);
    Task<T?> GetByIdAsync(string id, CancellationToken cancellationToken = default);
    Task<T?> GetByIdReadOnlyAsync(string id, CancellationToken cancellationToken = default);
    Task<T> CreateAsync(T entity, CancellationToken cancellationToken = default);
    Task CreateBatchAsync(IEnumerable<T> entities, CancellationToken cancellationToken = default);
    /// <summary>
    /// Marks the entity as modified in the EF ChangeTracker.
    /// Does NOT perform I/O — persistence is deferred to IUnitOfWork.CommitAsync
    /// (called by MediatorBus after the handler returns).
    /// </summary>
    void Update(string id, T entity);
    Task DeleteAsync(string id, CancellationToken cancellationToken = default);
    Task DeleteManyAsync(Expression<Func<T, bool>> filterExpression, CancellationToken cancellationToken = default);
}
