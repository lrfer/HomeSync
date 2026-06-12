using Microsoft.AspNetCore.SignalR;

namespace HomeSync.Api.Hubs;

public class SyncHub : Hub
{
    public async Task JoinFamilyGroup(string familyId)
    {
        if (!string.IsNullOrEmpty(familyId))
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, familyId);
        }
    }

    public async Task LeaveFamilyGroup(string familyId)
    {
        if (!string.IsNullOrEmpty(familyId))
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, familyId);
        }
    }

    public async Task NotifyPresence(string familyId, string userId, string userName, bool isShoppingPage)
    {
        if (!string.IsNullOrEmpty(familyId))
        {
            await Clients.Group(familyId).SendAsync("UserPresenceUpdated", userId, userName, isShoppingPage);
        }
    }
}
