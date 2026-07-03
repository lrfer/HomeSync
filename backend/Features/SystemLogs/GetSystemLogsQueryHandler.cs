using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;

namespace HomeSync.Api.Features.SystemLogs;

public class GetSystemLogsQueryHandler : IQueryHandler<GetSystemLogsQuery, (List<SystemLog> Logs, int TotalItems, int TotalPages)>
{
    private readonly IRepository<SystemLog> _logsRepository;

    public GetSystemLogsQueryHandler(IRepository<SystemLog> logsRepository)
    {
        _logsRepository = logsRepository;
    }

    public async Task<(List<SystemLog> Logs, int TotalItems, int TotalPages)> HandleAsync(GetSystemLogsQuery query, CancellationToken cancellationToken = default)
    {
        int safePageSize = Math.Clamp(query.PageSize, 1, 1000);
        int safePage = Math.Max(query.Page, 1);

        DateTime? adjustedTo = query.To.HasValue ? query.To.Value.Date.AddDays(1).AddTicks(-1) : null;
        var spec = new HomeSync.Api.Repositories.Specifications.SystemLogSpecification(
            query.Level, query.Source, query.Search, query.From, adjustedTo,
            (safePage - 1) * safePageSize, safePageSize);

        var totalItems = await _logsRepository.CountAsync(spec);
        var totalPages = (int)Math.Ceiling((double)totalItems / safePageSize);

        var paginatedLogs = await _logsRepository.FindReadOnlyAsync(spec);

        return (paginatedLogs, totalItems, totalPages);
    }
}
