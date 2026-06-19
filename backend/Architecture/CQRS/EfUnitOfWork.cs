using Microsoft.EntityFrameworkCore;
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
        catch (DbUpdateConcurrencyException ex)
        {
            throw new InvalidOperationException(
                "Erro de concorrência: O registro foi modificado ou excluído por outro usuário.", ex);
        }
    }
}
