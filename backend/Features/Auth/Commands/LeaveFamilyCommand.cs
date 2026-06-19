using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Models;
using Microsoft.Extensions.Caching.Memory;

namespace HomeSync.Api.Features.Auth.Commands;

public record LeaveFamilyCommand(string UserId) : ICommand<User>;

public class LeaveFamilyCommandHandler : ICommandHandler<LeaveFamilyCommand, User>
{
    private readonly IMediatorBus _mediator;
    private readonly IMemoryCache _memoryCache;

    public LeaveFamilyCommandHandler(IMediatorBus mediator, IMemoryCache memoryCache)
    {
        _mediator = mediator;
        _memoryCache = memoryCache;
    }

    public async Task<User> HandleAsync(LeaveFamilyCommand command, CancellationToken cancellationToken)
    {
        var user = await _mediator.QueryAsync(new GetUserByIdQuery(command.UserId), cancellationToken);
        if (user == null)
        {
            throw new Exceptions.NotFoundException("error.userNotFound");
        }

        if (!string.IsNullOrEmpty(user.FamilyId) && user.Role == Roles.FamilyAdmin)
        {
            await _mediator.SendAsync(new HandleFamilyAdminTransferCommand(command.UserId, user.FamilyId), cancellationToken);
        }

        user.FamilyId = null;
        user.Role = Roles.Member;
        user.AllowedTabs = new List<string> { AllowedTabs.Recipes, AllowedTabs.Shopping, AllowedTabs.Pantry, AllowedTabs.Diet, AllowedTabs.Dashboard };

        await _mediator.SendAsync(new UpdateUserCommand(command.UserId, user), cancellationToken);
        _memoryCache.Remove(CacheKeys.GetUserPermissionsKey(command.UserId));

        return user;
    }
}
