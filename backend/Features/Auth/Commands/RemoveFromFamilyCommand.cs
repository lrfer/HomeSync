using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Features.Auth.Services;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;

namespace HomeSync.Api.Features.Auth.Commands;

public record RemoveFromFamilyCommand(string RequestingUserId, string TargetUserId) : ICommand;

public class RemoveFromFamilyCommandHandler : ICommandHandler<RemoveFromFamilyCommand>
{
    private readonly IRepository<User> _userRepository;
    private readonly IUserPermissionsCache _permissionsCache;
    private readonly IFamilyAdminTransferService _transferService;

    public RemoveFromFamilyCommandHandler(IRepository<User> userRepository, IUserPermissionsCache permissionsCache, IFamilyAdminTransferService transferService)
    {
        _userRepository = userRepository;
        _permissionsCache = permissionsCache;
        _transferService = transferService;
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
            // R17-B4: transfere via serviço no MESMO escopo/UoW (era um SendAsync aninhado).
            await _transferService.HandleAsync(user.Id!, user.FamilyId, cancellationToken);
        }

        user.FamilyId = null;
        user.Role = Roles.Member;
        user.AllowedTabs = new List<string> { AllowedTabs.Recipes, AllowedTabs.Shopping, AllowedTabs.Pantry, AllowedTabs.Diet, AllowedTabs.Dashboard };
        
        _userRepository.Update(user.Id!, user);

        // Lazy reload: invalida e deixa a próxima leitura repovoar do banco (fonte da verdade).
        await _permissionsCache.InvalidateAsync(user.Id!, cancellationToken);
    }
}
