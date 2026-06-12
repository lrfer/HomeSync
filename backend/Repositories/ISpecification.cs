using System.Linq.Expressions;

namespace HomeSync.Api.Repositories;

public interface ISpecification<T>
{
    Expression<Func<T, bool>> Criteria { get; }
}
