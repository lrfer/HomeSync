using System;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories.Implementations;

namespace HomeSync.Api.Repositories.Specifications;

public class DietLogsByRangeSpec : BaseSpecification<DietLog>
{
    // R21-B7/T4: fail-CLOSED — perfil vazio filtra por "" e não retorna diários de outros perfis.
    public DietLogsByRangeSpec(DateTime start, DateTime end, string? profileId)
        : base(d => d.Date >= start &&
                    d.Date <= end &&
                    d.ProfileId == profileId)
    {
        ApplyOrderBy(d => d.Date);
    }
}
