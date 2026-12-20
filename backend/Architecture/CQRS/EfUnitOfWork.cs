using Microsoft.EntityFrameworkCore;
using HomeSync.Api.Exceptions;
using HomeSync.Api.Repositories;

namespace HomeSync.Api.Architecture.CQRS;

public class EfUnitOfWork : IUnitOfWork, IScopedStateReset
{
    private readonly AppDbContext _context;

    public EfUnitOfWork(AppDbContext context)
    {
        _context = context;
    }

    public bool HasActiveTransaction => _context.Database.CurrentTransaction != null;

    /// <summary>Descarta o que o DbContext acumulou na tentativa desfeita.</summary>
    public void ResetScopedState() => _context.ChangeTracker.Clear();

    public async Task<int> CommitAsync(CancellationToken cancellationToken = default)
    {
        // Dentro de uma transação explícita (ExecuteInTransactionAsync), o SaveChanges apenas
        // envia as mudanças ao banco — o commit da transação fica com o chamador externo.
        try
        {
            return await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConflictException("error.concurrencyConflict");
        }
    }

    public async Task ExecuteInTransactionAsync(Func<Task> action, CancellationToken cancellationToken = default)
    {
        await ExecuteInTransactionAsync(async () => { await action(); return true; }, cancellationToken);
    }

    public async Task<T> ExecuteInTransactionAsync<T>(Func<Task<T>> action, CancellationToken cancellationToken = default)
    {
        if (_context.Database.CurrentTransaction != null)
        {
            return await action();
        }

        var strategy = _context.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
            try
            {
                var result = await action();
                await transaction.CommitAsync(cancellationToken);
                return result;
            }
            catch (DbUpdateConcurrencyException)
            {
                throw new ConflictException("error.concurrencyConflict");
            }
        });
    }
}
