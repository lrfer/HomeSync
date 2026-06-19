using System;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories.Implementations;

namespace HomeSync.Api.Repositories.Specifications;

public class RecipesByProfileSpec : BaseSpecification<Recipe>
{
    public RecipesByProfileSpec(string? profileId, int? page = null, int? pageSize = null)
        : base(r => string.IsNullOrEmpty(profileId) || r.ProfileId == profileId)
    {
        ApplyOrderByDescending(r => r.CreatedAt);
        if (page.HasValue && pageSize.HasValue)
        {
            ApplyPaging((page.Value - 1) * pageSize.Value, pageSize.Value);
        }
    }
}
