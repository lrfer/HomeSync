using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories.Interfaces;

namespace HomeSync.Api.Repositories.Implementations;

public class SqlRepository<T> : IRepository<T> where T : class, IEntity
{
    private readonly AppDbContext _context;
    private readonly DbSet<T> _dbSet;

    public SqlRepository(AppDbContext context)
    {
        _context = context;
        _dbSet = _context.Set<T>();
    }

    public async Task<List<T>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        return await _dbSet.ToListAsync(cancellationToken);
    }

    public async Task<List<T>> GetAllReadOnlyAsync(CancellationToken cancellationToken = default)
    {
        return await _dbSet.AsNoTracking().ToListAsync(cancellationToken);
    }

    public async Task<List<T>> FindAsync(Expression<Func<T, bool>> filterExpression, CancellationToken cancellationToken = default)
    {
        return await _dbSet.Where(filterExpression).ToListAsync(cancellationToken);
    }

    public async Task<List<T>> FindReadOnlyAsync(Expression<Func<T, bool>> filterExpression, CancellationToken cancellationToken = default)
    {
        return await _dbSet.AsNoTracking().Where(filterExpression).ToListAsync(cancellationToken);
    }

    public async Task<List<T>> FindAsync(ISpecification<T> spec, CancellationToken cancellationToken = default)
    {
        var query = _dbSet.Where(spec.Criteria);
        if (spec.OrderBy != null)
        {
            query = query.OrderBy(spec.OrderBy);
        }
        else if (spec.OrderByDescending != null)
        {
            query = query.OrderByDescending(spec.OrderByDescending);
        }
        if (spec.IsPagingEnabled)
        {
            query = query.Skip(spec.Skip).Take(spec.Take);
        }
        return await query.ToListAsync(cancellationToken);
    }

    public async Task<List<T>> FindReadOnlyAsync(ISpecification<T> spec, CancellationToken cancellationToken = default)
    {
        var query = _dbSet.AsNoTracking().Where(spec.Criteria);
        if (spec.OrderBy != null)
        {
            query = query.OrderBy(spec.OrderBy);
        }
        else if (spec.OrderByDescending != null)
        {
            query = query.OrderByDescending(spec.OrderByDescending);
        }
        if (spec.IsPagingEnabled)
        {
            query = query.Skip(spec.Skip).Take(spec.Take);
        }
        return await query.ToListAsync(cancellationToken);
    }

    public async Task<int> CountAsync(ISpecification<T> spec, CancellationToken cancellationToken = default)
    {
        return await _dbSet.CountAsync(spec.Criteria, cancellationToken);
    }

    public async Task<T?> FindOneAsync(Expression<Func<T, bool>> filterExpression, CancellationToken cancellationToken = default)
    {
        return await _dbSet.FirstOrDefaultAsync(filterExpression, cancellationToken);
    }

    public async Task<T?> FindOneReadOnlyAsync(Expression<Func<T, bool>> filterExpression, CancellationToken cancellationToken = default)
    {
        return await _dbSet.AsNoTracking().FirstOrDefaultAsync(filterExpression, cancellationToken);
    }

    public async Task<T?> FindOneAsync(ISpecification<T> spec, CancellationToken cancellationToken = default)
    {
        return await _dbSet.FirstOrDefaultAsync(spec.Criteria, cancellationToken);
    }

    public async Task<T?> FindOneReadOnlyAsync(ISpecification<T> spec, CancellationToken cancellationToken = default)
    {
        return await _dbSet.AsNoTracking().FirstOrDefaultAsync(spec.Criteria, cancellationToken);
    }

    public async Task<T?> GetByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        return await _dbSet.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
    }

    public async Task<T?> GetByIdReadOnlyAsync(string id, CancellationToken cancellationToken = default)
    {
        return await _dbSet.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
    }

    public async Task<T> CreateAsync(T entity, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(entity.Id))
        {
            entity.Id = Guid.NewGuid().ToString();
        }
        else
        {
            var existing = await GetByIdAsync(entity.Id, cancellationToken);
            if (existing != null)
            {
                return existing;
            }
        }
        await _dbSet.AddAsync(entity, cancellationToken);
        return entity;
    }

    public async Task CreateBatchAsync(IEnumerable<T> entities, CancellationToken cancellationToken = default)
    {
        var toAdd = new List<T>();
        foreach (var entity in entities)
        {
            if (string.IsNullOrEmpty(entity.Id))
            {
                entity.Id = Guid.NewGuid().ToString();
                toAdd.Add(entity);
            }
            else
            {
                var existing = await GetByIdAsync(entity.Id, cancellationToken);
                if (existing == null)
                {
                    toAdd.Add(entity);
                }
            }
        }
        if (toAdd.Any())
        {
            await _dbSet.AddRangeAsync(toAdd, cancellationToken);
        }
    }

    public void Update(string id, T entity)
    {
        var entry = _context.Entry(entity);
        if (entry.State == EntityState.Detached)
        {
            var local = _dbSet.Local.FirstOrDefault(e => e.Id == id);
            if (local != null)
            {
                _context.Entry(local).CurrentValues.SetValues(entity);
            }
            else
            {
                _dbSet.Update(entity);
            }
        }
        else
        {
            _dbSet.Update(entity);
        }
    }

    public async Task DeleteAsync(string id, CancellationToken cancellationToken = default)
    {
        var entity = await GetByIdAsync(id, cancellationToken);
        if (entity != null)
        {
            _dbSet.Remove(entity);
        }
    }

    public async Task DeleteManyAsync(Expression<Func<T, bool>> filterExpression, CancellationToken cancellationToken = default)
    {
        var entities = await _dbSet.Where(filterExpression).ToListAsync(cancellationToken);
        if (entities.Any())
        {
            _dbSet.RemoveRange(entities);
        }
    }
}
