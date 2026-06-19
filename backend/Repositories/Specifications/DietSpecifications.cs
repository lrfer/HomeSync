using System;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories.Implementations;

namespace HomeSync.Api.Repositories.Specifications;

public class DietLogsByRangeSpec : BaseSpecification<DietLog>
{
    public DietLogsByRangeSpec(DateTime start, DateTime end, string? profileId)
        : base(d => d.Date >= start && 
                    d.Date <= end && 
                    (string.IsNullOrEmpty(profileId) || d.ProfileId == profileId))
    {
        ApplyOrderBy(d => d.Date);
    }
}
