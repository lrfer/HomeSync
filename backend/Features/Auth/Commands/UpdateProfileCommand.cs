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

public record UpdateProfileCommand(string Id, UserProfile Profile) : ICommand;

public class UpdateProfileCommandHandler : ICommandHandler<UpdateProfileCommand>
{
    private readonly IRepository<UserProfile> _profileRepository;
    private readonly IUserContext _userContext;

    public UpdateProfileCommandHandler(IRepository<UserProfile> profileRepository, IUserContext userContext)
    {
        _profileRepository = profileRepository;
        _userContext = userContext;
    }

    public async Task HandleAsync(UpdateProfileCommand command, CancellationToken cancellationToken = default)
    {
        // Autorização no domínio (R17-S1): só atualiza perfil do próprio dono; senão NotFound (sem enumeração).
        var existing = await _profileRepository.GetByIdAsync(command.Id, cancellationToken);
        if (existing == null || !ProfileOwnership.IsOwnedBy(existing, _userContext))
        {
            throw new Exceptions.NotFoundException("error.profileNotFound");
        }
        // Preserva o OwnerId: o UserProfileDto não carrega OwnerId, então Map<UserProfile>(dto) o
        // traz NULL e o SetValues zeraria o dono. OwnerId==null torna o perfil "legado" =
        // visível/editável/deletável por TODOS os usuários de qualquer família (IDOR cross-tenant).
        // (CreatedAt é protegido globalmente no AppDbContext.SaveChanges.)
        command.Profile.OwnerId = existing.OwnerId;
        _profileRepository.Update(command.Id, command.Profile);
    }
}
