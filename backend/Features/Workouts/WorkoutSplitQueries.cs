using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Models;
using HomeSync.Api.Services;

namespace HomeSync.Api.Features.Workouts;

// --- Queries ---

public record GetWorkoutSplitsQuery : IQuery<List<WorkoutSplit>>;

public record GetWorkoutSplitByIdQuery(string Id) : IQuery<WorkoutSplit>;

// --- Handlers ---

public class GetWorkoutSplitsQueryHandler : IQueryHandler<GetWorkoutSplitsQuery, List<WorkoutSplit>>
{
    private readonly IRepository<WorkoutSplit> _repository;
    private readonly IUserContext _userContext;

    public GetWorkoutSplitsQueryHandler(IRepository<WorkoutSplit> repository, IUserContext userContext)
    {
        _repository = repository;
        _userContext = userContext;
    }

    public async Task<List<WorkoutSplit>> HandleAsync(GetWorkoutSplitsQuery query, CancellationToken cancellationToken = default)
    {
        var scopeId = _userContext.GetRequiredPersonalScopeId();
        var splits = await _repository.FindReadOnlyAsync(s => s.ProfileId == scopeId, cancellationToken);
        return splits.OrderBy(s => s.Position).ThenByDescending(s => s.CreatedAt).ToList();
    }
}

public class GetWorkoutSplitByIdQueryHandler : IQueryHandler<GetWorkoutSplitByIdQuery, WorkoutSplit>
{
    private readonly IRepository<WorkoutSplit> _repository;
    private readonly IUserContext _userContext;

    public GetWorkoutSplitByIdQueryHandler(IRepository<WorkoutSplit> repository, IUserContext userContext)
    {
        _repository = repository;
        _userContext = userContext;
    }

    public Task<WorkoutSplit> HandleAsync(GetWorkoutSplitByIdQuery query, CancellationToken cancellationToken = default)
        => WorkoutSplitAccess.GetOwnedAsync(_repository, _userContext, query.Id, cancellationToken);
}
