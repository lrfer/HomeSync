using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;

namespace HomeSync.Api.Features.Diet;

// --- Queries ---

public record GetDietLogByDateQuery(DateTime Date) : IQuery<DietLog?>;

public record GetDietLogsByRangeQuery(DateTime From, DateTime To) : IQuery<List<DietLog>>;

// --- Handlers ---

public class GetDietLogByDateQueryHandler : IQueryHandler<GetDietLogByDateQuery, DietLog?>
{
    private readonly IDietLogRepository _dietLogRepository;
    private readonly IUserContext _userContext;

    public GetDietLogByDateQueryHandler(IDietLogRepository dietLogRepository, IUserContext userContext)
    {
        _dietLogRepository = dietLogRepository;
        _userContext = userContext;
    }

    public async Task<DietLog?> HandleAsync(GetDietLogByDateQuery query, CancellationToken cancellationToken = default)
    {
        var profileId = _userContext.GetRequiredActiveProfileId();
        // R21-B7/T4: fail-CLOSED — perfil vazio não retorna diário de outro perfil.
        if (string.IsNullOrEmpty(profileId)) return null;
        var startOfDay = DateTime.SpecifyKind(query.Date.Date, DateTimeKind.Utc);
        var endOfDay = DateTime.SpecifyKind(startOfDay.AddDays(1), DateTimeKind.Utc);
        return await _dietLogRepository.FindOneAsync(d =>
            d.Date >= startOfDay &&
            d.Date < endOfDay &&
            d.ProfileId == profileId, cancellationToken);
    }
}

public class GetDietLogsByRangeQueryHandler : IQueryHandler<GetDietLogsByRangeQuery, List<DietLog>>
{
    private readonly IDietLogRepository _dietLogRepository;
    private readonly IUserContext _userContext;

    public GetDietLogsByRangeQueryHandler(IDietLogRepository dietLogRepository, IUserContext userContext)
    {
        _dietLogRepository = dietLogRepository;
        _userContext = userContext;
    }

    public async Task<List<DietLog>> HandleAsync(GetDietLogsByRangeQuery query, CancellationToken cancellationToken = default)
    {
        var profileId = _userContext.GetRequiredActiveProfileId();
        var start = DateTime.SpecifyKind(query.From.Date, DateTimeKind.Utc);
        var end = DateTime.SpecifyKind(query.To.Date, DateTimeKind.Utc);
        
        var spec = new Repositories.Specifications.DietLogsByRangeSpec(start, end, profileId);
        return await _dietLogRepository.FindReadOnlyAsync(spec, cancellationToken);
    }
}
