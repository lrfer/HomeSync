using System.Threading;
using System.Threading.Tasks;

namespace HomeSync.Api.Architecture.CQRS;

public interface IQueryHandler<in TQuery, TResult> where TQuery : IQuery<TResult>
{
    Task<TResult> HandleAsync(TQuery query, CancellationToken cancellationToken = default);
}
