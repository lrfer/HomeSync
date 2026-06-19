using System.Security.Claims;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Features.Auth;
using HomeSync.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Caching.Memory;

namespace HomeSync.Api.Authorization;

public class TabAuthorizationHandler : AuthorizationHandler<TabRequirement>
{
    private readonly IMediatorBus _mediator;
    private readonly IMemoryCache _memoryCache;

    public TabAuthorizationHandler(IMediatorBus mediator, IMemoryCache memoryCache)
    {
        _mediator = mediator;
        _memoryCache = memoryCache;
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
        if (!_memoryCache.TryGetValue(cacheKey, out CachedUserPermissions? cached) || cached == null)
        {
            var user = await _mediator.QueryAsync(new GetUserByIdQuery(userId));
            if (user == null)
                return;

            cached = new CachedUserPermissions(user.Role, user.AllowedTabs, user.FamilyId);
            _memoryCache.Set(cacheKey, cached,
                new MemoryCacheEntryOptions().SetAbsoluteExpiration(TimeSpan.FromMinutes(30)));
        }

        if (cached.AllowedTabs.Contains(requirement.Tab))
            context.Succeed(requirement);
    }
}
