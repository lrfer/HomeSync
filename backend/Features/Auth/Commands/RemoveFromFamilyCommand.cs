using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;

namespace HomeSync.Api.Features.Auth.Commands;

public record RemoveFromFamilyCommand(string RequestingUserId, string TargetUserId) : ICommand;

public class RemoveFromFamilyCommandHandler : ICommandHandler<RemoveFromFamilyCommand>
{
    private readonly IRepository<User> _userRepository;
    private readonly IUserPermissionsCache _permissionsCache;
    private readonly IMediatorBus _mediator;

    public RemoveFromFamilyCommandHandler(IRepository<User> userRepository, IUserPermissionsCache permissionsCache, IMediatorBus mediator)
    {
        _userRepository = userRepository;
        _permissionsCache = permissionsCache;
        _mediator = mediator;
    }

    public async Task HandleAsync(RemoveFromFamilyCommand command, CancellationToken cancellationToken = default)
    {
        var requester = await _userRepository.GetByIdAsync(command.RequestingUserId, cancellationToken);
        if (requester == null)
        {
            throw new Exceptions.NotFoundException("error.userNotFound");
        }

        bool isAllowed = false;
        if (requester.Role == Roles.SystemAdmin)
        {
            isAllowed = true;
        }
        else if (requester.Role == Roles.FamilyAdmin && requester.AllowedTabs.Contains(AllowedTabs.RemoveMember))
        {
            var targetCheck = await _userRepository.GetByIdAsync(command.TargetUserId, cancellationToken);
            if (targetCheck != null && targetCheck.FamilyId == requester.FamilyId)
            {
                isAllowed = true;
            }
        }

        if (!isAllowed)
        {
            throw new Exceptions.ForbiddenException("error.onlyAdminsCanRemoveMembers");
        }

        var user = await _userRepository.GetByIdAsync(command.TargetUserId, cancellationToken);
        if (user == null)
        {
            throw new Exceptions.NotFoundException("error.userNotFound");
        }

        if (!string.IsNullOrEmpty(user.FamilyId) && user.Role == Roles.FamilyAdmin)
        {
            await _mediator.SendAsync(new HandleFamilyAdminTransferCommand(user.Id!, user.FamilyId), cancellationToken);
        }

        user.FamilyId = null;
        user.Role = Roles.Member;
        user.AllowedTabs = new List<string> { AllowedTabs.Recipes, AllowedTabs.Shopping, AllowedTabs.Pantry, AllowedTabs.Diet, AllowedTabs.Dashboard };
        
        await _userRepository.UpdateAsync(user.Id!, user, cancellationToken);

        // Lazy reload: invalida e deixa a próxima leitura repovoar do banco (fonte da verdade).
        await _permissionsCache.InvalidateAsync(user.Id!, cancellationToken);
    }
}
