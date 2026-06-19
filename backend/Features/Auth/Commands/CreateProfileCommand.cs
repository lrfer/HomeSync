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
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace HomeSync.Api.Features.Auth.Commands;

public record CreateProfileCommand(UserProfile Profile) : ICommand<UserProfile>;

public class CreateProfileCommandHandler : ICommandHandler<CreateProfileCommand, UserProfile>
{
    private readonly IRepository<UserProfile> _profileRepository;
    private readonly IUserContext _userContext;

    public CreateProfileCommandHandler(IRepository<UserProfile> profileRepository, IUserContext userContext)
    {
        _profileRepository = profileRepository;
        _userContext = userContext;
    }

    public async Task<UserProfile> HandleAsync(CreateProfileCommand command, CancellationToken cancellationToken = default)
    {
        var profile = command.Profile;
        profile.OwnerId = _userContext.FamilyId ?? _userContext.UserId;
        profile.CreatedAt = DateTime.UtcNow;
        await _profileRepository.CreateAsync(profile);
        return profile;
    }
}
