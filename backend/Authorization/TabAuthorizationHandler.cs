using System.Security.Claims;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Features.Auth;
using HomeSync.Api.Models;
using HomeSync.Api.Services;
using Microsoft.AspNetCore.Authorization;

namespace HomeSync.Api.Authorization;

public class TabAuthorizationHandler : AuthorizationHandler<TabRequirement>
{
    private readonly IMediatorBus _mediator;
    private readonly IUserPermissionsCache _permissionsCache;

    public TabAuthorizationHandler(IMediatorBus mediator, IUserPermissionsCache permissionsCache)
    {
        _mediator = mediator;
        _permissionsCache = permissionsCache;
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

        // Cache resiliente (fail-open): falha de Redis devolve null → busca no banco.
        var cached = await _permissionsCache.TryGetAsync(userId);
        if (cached == null)
        {
            var user = await _mediator.QueryAsync(new GetUserByIdQuery(userId));
            if (user == null)
                return;

            cached = new CachedUserPermissions(user.Role, user.AllowedTabs, user.FamilyId);
            await _permissionsCache.SetAsync(userId, cached);
        }

        if (cached.AllowedTabs.Contains(requirement.Tab))
            context.Succeed(requirement);
    }
}
