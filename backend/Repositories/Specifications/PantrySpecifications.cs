using System;
using System.Linq.Expressions;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories.Implementations;

namespace HomeSync.Api.Repositories.Specifications;

public class PantryItemsByProfileSpec : BaseSpecification<PantryItem>
{
    public PantryItemsByProfileSpec(string? profileId)
        : base(p => profileId == null || p.ProfileId == profileId)
    {
        ApplyOrderBy(p => p.Name);
    }
}

public class PantryItemsExpiringSpec : BaseSpecification<PantryItem>
{
    public PantryItemsExpiringSpec(int days, string? profileId)
        : base(p => p.ExpirationDate != null 
                    && p.ExpirationDate <= DateTime.UtcNow.AddDays(days) 
                    && p.ExpirationDate >= DateTime.UtcNow
                    && (profileId == null || p.ProfileId == profileId))
    {
        ApplyOrderBy(p => p.ExpirationDate!);
    }
}
