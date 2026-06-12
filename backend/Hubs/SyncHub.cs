using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using System.Security.Claims;

namespace HomeSync.Api.Hubs;

[Authorize]
public class SyncHub : Hub
{
    public async Task JoinFamilyGroup(string familyId)
    {
        if (!string.IsNullOrEmpty(familyId) && IsUserInFamily(familyId))
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, familyId);
        }
    }

    public async Task LeaveFamilyGroup(string familyId)
    {
        if (!string.IsNullOrEmpty(familyId) && IsUserInFamily(familyId))
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, familyId);
        }
    }

    public async Task NotifyPresence(string familyId, string userId, string userName, bool isShoppingPage)
    {
        if (!string.IsNullOrEmpty(familyId) && IsUserInFamily(familyId))
        {
            var authUserId = Context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (authUserId == userId)
            {
                await Clients.Group(familyId).SendAsync("UserPresenceUpdated", userId, userName, isShoppingPage);
            }
        }
    }

    private bool IsUserInFamily(string familyId)
    {
        var userFamilyId = Context.User?.FindFirst("FamilyId")?.Value;
        return userFamilyId == familyId;
    }
}
