using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.DTOs.Requests;
using HomeSync.Api.Services;
using Microsoft.Extensions.Caching.Distributed;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace HomeSync.Api.Features.Auth.Commands;

public record UpdateMemberRoleCommand(string RequestingUserId, string TargetUserId, UpdateMemberRequest Request) : ICommand;

public class UpdateMemberRoleCommandHandler : ICommandHandler<UpdateMemberRoleCommand>
{
    private readonly IRepository<User> _userRepository;
    private readonly IDistributedCache _distributedCache;

    public UpdateMemberRoleCommandHandler(IRepository<User> userRepository, IDistributedCache distributedCache)
    {
        _userRepository = userRepository;
        _distributedCache = distributedCache;
    }

    public async Task HandleAsync(UpdateMemberRoleCommand command, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(command.RequestingUserId))
        {
            throw new Exceptions.BadRequestException("error.requesterIdRequired");
        }

        var requester = await _userRepository.GetByIdAsync(command.RequestingUserId, cancellationToken);
        if (requester == null)
        {
            throw new Exceptions.NotFoundException("error.userNotFound");
        }

        var user = await _userRepository.GetByIdAsync(command.TargetUserId, cancellationToken);
        if (user == null)
        {
            throw new Exceptions.NotFoundException("error.userNotFound");
        }

        var request = command.Request;

        if (requester.Role == Roles.SystemAdmin)
        {
            user.UpdatePrivileges(request.Role, request.AllowedTabs);
        }
        else if (requester.Role == Roles.FamilyAdmin)
        {
            if (user.FamilyId != requester.FamilyId)
            {
                throw new Exceptions.ForbiddenException("error.onlyManageOwnFamily");
            }

            if (request.Role == Roles.SystemAdmin || user.Role == Roles.SystemAdmin)
            {
                throw new Exceptions.ForbiddenException("error.systemAdminOnlyManageSystemAdmin");
            }

            bool isTransitioningToFamilyAdmin = user.Role != Roles.FamilyAdmin && request.Role == Roles.FamilyAdmin;

            var nextTabs = request.AllowedTabs;
            if (isTransitioningToFamilyAdmin)
            {
                if (!nextTabs.Contains(AllowedTabs.Recipes))
                {
                    nextTabs.Add(AllowedTabs.Recipes);
                }
                if (!nextTabs.Contains(AllowedTabs.RemoveMember))
                {
                    nextTabs.Add(AllowedTabs.RemoveMember);
                }
            }
            else
            {
                bool targetHadRemoveMember = user.AllowedTabs.Contains(AllowedTabs.RemoveMember);
                bool requestHasRemoveMember = nextTabs.Contains(AllowedTabs.RemoveMember);

                if (targetHadRemoveMember != requestHasRemoveMember)
                {
                    throw new Exceptions.ForbiddenException("error.systemAdminOnlyManageRemoveMemberPermission");
                }
            }

            user.UpdatePrivileges(request.Role, nextTabs);
        }
        else
        {
            throw new Exceptions.ForbiddenException("error.noPermissionToModifyRoles");
        }

        await _userRepository.UpdateAsync(command.TargetUserId, user, cancellationToken);

        var cacheEntryOptions = new DistributedCacheEntryOptions()
            .SetAbsoluteExpiration(TimeSpan.FromMinutes(30));
        await _distributedCache.SetStringAsync(CacheKeys.GetUserPermissionsKey(command.TargetUserId), JsonSerializer.Serialize(new CachedUserPermissions(user.Role, user.AllowedTabs, user.FamilyId)), cacheEntryOptions);
    }
}
