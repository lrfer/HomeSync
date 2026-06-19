using System;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories.Implementations;

namespace HomeSync.Api.Repositories.Specifications;

public class SystemLogSpecification : BaseSpecification<SystemLog>
{
    public SystemLogSpecification(
        string? level,
        string? source,
        string? search,
        DateTime? from,
        DateTime? to,
        int skip = 0,
        int take = 1000)
        : base(log =>
            (string.IsNullOrEmpty(level) || level == "all" || log.Level == level) &&
            (string.IsNullOrEmpty(source) || source == "all" || log.Source == source) &&
            (string.IsNullOrEmpty(search) || 
                (log.Message != null && log.Message.ToLower().Contains(search.ToLower())) ||
                (log.StackTrace != null && log.StackTrace.ToLower().Contains(search.ToLower())) ||
                (log.RequestPath != null && log.RequestPath.ToLower().Contains(search.ToLower()))) &&
            (!from.HasValue || log.CreatedAt >= from.Value) &&
            (!to.HasValue || log.CreatedAt <= to.Value))
    {
        ApplyOrderByDescending(log => log.CreatedAt);
        if (take > 0)
        {
            ApplyPaging(skip, take);
        }
    }
}
