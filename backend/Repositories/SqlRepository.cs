using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;

namespace HomeSync.Api.Repositories;

public class SqlRepository<T> : IRepository<T> where T : class, IEntity
{
    private readonly AppDbContext _context;
    private readonly DbSet<T> _dbSet;

    public SqlRepository(AppDbContext context)
    {
        _context = context;
        _dbSet = _context.Set<T>();
    }

    public async Task<List<T>> GetAllAsync()
    {
        return await _dbSet.ToListAsync();
    }

    public async Task<List<T>> FindAsync(Expression<Func<T, bool>> filterExpression)
    {
        return await _dbSet.Where(filterExpression).ToListAsync();
    }

    public async Task<List<T>> FindAsync(ISpecification<T> spec)
    {
        return await _dbSet.Where(spec.Criteria).ToListAsync();
    }

    public async Task<T?> FindOneAsync(Expression<Func<T, bool>> filterExpression)
    {
        return await _dbSet.FirstOrDefaultAsync(filterExpression);
    }

    public async Task<T?> FindOneAsync(ISpecification<T> spec)
    {
        return await _dbSet.FirstOrDefaultAsync(spec.Criteria);
    }

    public async Task<T?> GetByIdAsync(string id)
    {
        return await _dbSet.FirstOrDefaultAsync(x => x.Id == id);
    }

    public async Task<T> CreateAsync(T document)
    {
        if (string.IsNullOrEmpty(document.Id))
        {
            document.Id = Guid.NewGuid().ToString();
        }
        else
        {
            var existing = await GetByIdAsync(document.Id);
            if (existing != null)
            {
                return existing;
            }
        }
        await _dbSet.AddAsync(document);
        await _context.SaveChangesAsync();
        return document;
    }

    public async Task CreateBatchAsync(IEnumerable<T> documents)
    {
        var toAdd = new List<T>();
        foreach (var doc in documents)
        {
            if (string.IsNullOrEmpty(doc.Id))
            {
                doc.Id = Guid.NewGuid().ToString();
                toAdd.Add(doc);
            }
            else
            {
                var existing = await GetByIdAsync(doc.Id);
                if (existing == null)
                {
                    toAdd.Add(doc);
                }
            }
        }
        if (toAdd.Any())
        {
            await _dbSet.AddRangeAsync(toAdd);
            await _context.SaveChangesAsync();
        }
    }

    public async Task UpdateAsync(string id, T document)
    {
        var entry = _context.Entry(document);
        if (entry.State == EntityState.Detached)
        {
            var trackedEntry = _context.ChangeTracker.Entries<T>()
                .FirstOrDefault(e => e.Entity.Id == id);

            if (trackedEntry != null)
            {
                trackedEntry.CurrentValues.SetValues(document);
            }
            else
            {
                _dbSet.Attach(document);
                entry.State = EntityState.Modified;
            }
        }

        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw new InvalidOperationException("Erro de concorrência: O registro foi modificado ou excluído por outro usuário.", ex);
        }
    }

    public async Task DeleteAsync(string id)
    {
        var entity = await GetByIdAsync(id);
        if (entity != null)
        {
            _dbSet.Remove(entity);
            await _context.SaveChangesAsync();
        }
    }

    public async Task DeleteManyAsync(Expression<Func<T, bool>> filterExpression)
    {
        var entities = await _dbSet.Where(filterExpression).ToListAsync();
        if (entities.Any())
        {
            _dbSet.RemoveRange(entities);
            await _context.SaveChangesAsync();
        }
    }
}
