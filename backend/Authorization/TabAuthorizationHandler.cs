using System.Security.Claims;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Features.Auth;
using HomeSync.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Caching.Distributed;
using System.Text.Json;

namespace HomeSync.Api.Authorization;

public class TabAuthorizationHandler : AuthorizationHandler<TabRequirement>
{
    private readonly IMediatorBus _mediator;
    private readonly IDistributedCache _distributedCache;

    public TabAuthorizationHandler(IMediatorBus mediator, IDistributedCache distributedCache)
    {
        _mediator = mediator;
        _distributedCache = distributedCache;
    }

    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context, TabRequirement requirement)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
            return;

        var role = context.User.FindFirstValue(ClaimTypes.Role);
        if (role == Roles.SystemAdmin)
        {
            context.Succeed(requirement);
            return;
        }

        var cacheKey = CacheKeys.GetUserPermissionsKey(userId);
        var cachedData = await _distributedCache.GetStringAsync(cacheKey);
        CachedUserPermissions? cached = null;
        if (!string.IsNullOrEmpty(cachedData))
        {
            cached = JsonSerializer.Deserialize<CachedUserPermissions>(cachedData);
        }

        if (cached == null)
        {
            var user = await _mediator.QueryAsync(new GetUserByIdQuery(userId));
            if (user == null)
                return;

            cached = new CachedUserPermissions(user.Role, user.AllowedTabs, user.FamilyId);
            await _distributedCache.SetStringAsync(cacheKey, JsonSerializer.Serialize(cached),
                new DistributedCacheEntryOptions().SetAbsoluteExpiration(TimeSpan.FromMinutes(30)));
        }

        if (cached.AllowedTabs.Contains(requirement.Tab))
            context.Succeed(requirement);
    }
}
