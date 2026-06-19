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

public record JoinFamilyCommand(string UserId, string Code) : ICommand<bool>;

public class JoinFamilyCommandHandler : ICommandHandler<JoinFamilyCommand, bool>
{
    private readonly IRepository<Family> _familyRepository;
    private readonly IRepository<User> _userRepository;

    public JoinFamilyCommandHandler(IRepository<Family> familyRepository, IRepository<User> userRepository)
    {
        _familyRepository = familyRepository;
        _userRepository = userRepository;
    }

    public async Task<bool> HandleAsync(JoinFamilyCommand command, CancellationToken cancellationToken = default)
    {
        var codeClean = command.Code.ToUpperInvariant().Trim();
        var family = await _familyRepository.FindOneAsync(f => f.FamilyCode == codeClean);
        if (family == null) return false;

        var user = await _userRepository.GetByIdAsync(command.UserId);
        if (user == null) return false;

        user.FamilyId = family.Id;
        user.Role = Roles.Member;
        await _userRepository.UpdateAsync(command.UserId, user);
        return true;
    }
}
