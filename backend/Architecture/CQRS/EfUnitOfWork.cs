using Microsoft.EntityFrameworkCore;
using HomeSync.Api.Exceptions;
using HomeSync.Api.Repositories;

namespace HomeSync.Api.Architecture.CQRS;

public class EfUnitOfWork : IUnitOfWork
{
    private readonly AppDbContext _context;

    public EfUnitOfWork(AppDbContext context)
    {
        _context = context;
    }

    public async Task<int> CommitAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // R17-B2: com o bump de Version (AppDbContext.BumpVersions) a OCC passou a detectar
            // conflitos de verdade. Traduz para ConflictException (HTTP 409) — retryável pelo
            // cliente/fila offline — em vez de um InvalidOperationException genérico (que virava 500).
            throw new ConflictException("error.concurrencyConflict");
        }
    }
}
