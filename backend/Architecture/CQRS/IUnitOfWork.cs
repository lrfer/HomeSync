namespace HomeSync.Api.Architecture.CQRS;

public interface IUnitOfWork
{
    Task<int> CommitAsync(CancellationToken cancellationToken = default);
}
