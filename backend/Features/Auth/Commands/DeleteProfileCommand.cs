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

public record DeleteProfileCommand(string Id) : ICommand;

public class DeleteProfileCommandHandler : ICommandHandler<DeleteProfileCommand>
{
    private readonly IRepository<UserProfile> _profileRepository;
    private readonly IUserContext _userContext;

    public DeleteProfileCommandHandler(IRepository<UserProfile> profileRepository, IUserContext userContext)
    {
        _profileRepository = profileRepository;
        _userContext = userContext;
    }

    public async Task HandleAsync(DeleteProfileCommand command, CancellationToken cancellationToken = default)
    {
        // Autorização no domínio (R17-S1): só exclui perfil do próprio dono; senão NotFound (sem enumeração).
        var existing = await _profileRepository.GetByIdAsync(command.Id, cancellationToken);
        if (existing == null || !ProfileOwnership.IsOwnedBy(existing, _userContext))
        {
            throw new Exceptions.NotFoundException("error.profileNotFound");
        }
        await _profileRepository.DeleteAsync(command.Id, cancellationToken);
    }
}
