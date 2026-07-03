using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using System.Security.Claims;
using Microsoft.Extensions.DependencyInjection;
using System.Threading.Tasks;

namespace HomeSync.Api.Hubs;

[Authorize]
public class SyncHub : Hub
{
    public async Task JoinFamilyGroup(string familyId)
    {
        if (!string.IsNullOrEmpty(familyId) && await IsUserInFamily(familyId))
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, familyId);
        }
    }

    public async Task LeaveFamilyGroup(string familyId)
    {
        if (!string.IsNullOrEmpty(familyId) && await IsUserInFamily(familyId))
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, familyId);
        }
    }

    public async Task NotifyPresence(string familyId, string userId, string userName, bool isShoppingPage)
    {
        if (!string.IsNullOrEmpty(familyId) && await IsUserInFamily(familyId))
        {
            var authUserId = Context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (authUserId == userId)
            {
                await Clients.Group(familyId).SendAsync("UserPresenceUpdated", userId, userName, isShoppingPage);
            }
        }
    }

    private async Task<bool> IsUserInFamily(string familyId)
    {
        var userId = Context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userId)) return false;

        var httpContext = Context.GetHttpContext();
        if (httpContext == null) return false;

        var permissionsCache = httpContext.RequestServices.GetService<HomeSync.Api.Services.IUserPermissionsCache>();
        if (permissionsCache != null)
        {
            var perms = await permissionsCache.TryGetAsync(userId);
            if (perms != null)
            {
                return perms.FamilyId == familyId;
            }
        }

        var mediator = httpContext.RequestServices.GetService<HomeSync.Api.Architecture.CQRS.IMediatorBus>();
        if (mediator != null)
        {
            var user = await mediator.QueryAsync(new HomeSync.Api.Features.Auth.GetUserByIdQuery(userId));
            return user?.FamilyId == familyId;
        }

        return false;
    }
}
