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

public record CreateFamilyCommand(string Name, string CreatorUserId) : ICommand<Family>;

public class CreateFamilyCommandHandler : ICommandHandler<CreateFamilyCommand, Family>
{
    private readonly IRepository<Family> _familyRepository;
    private readonly IRepository<User> _userRepository;

    public CreateFamilyCommandHandler(IRepository<Family> familyRepository, IRepository<User> userRepository)
    {
        _familyRepository = familyRepository;
        _userRepository = userRepository;
    }

    public async Task<Family> HandleAsync(CreateFamilyCommand command, CancellationToken cancellationToken = default)
    {
        string code;
        do
        {
            code = GenerateRandomCode();
        } while (await _familyRepository.FindOneAsync(f => f.FamilyCode == code) != null);

        var family = new Family
        {
            Name = command.Name,
            CreatorUserId = command.CreatorUserId,
            FamilyCode = code,
            CreatedAt = DateTime.UtcNow
        };
        await _familyRepository.CreateAsync(family);
        
        var creator = await _userRepository.GetByIdAsync(command.CreatorUserId);
        if (creator != null)
        {
            creator.FamilyId = family.Id;
            creator.Role = Roles.FamilyAdmin;
            if (creator.AllowedTabs == null)
            {
                creator.AllowedTabs = new List<string>();
            }
            if (!creator.AllowedTabs.Contains(AllowedTabs.RemoveMember))
            {
                creator.AllowedTabs.Add(AllowedTabs.RemoveMember);
            }
            await _userRepository.UpdateAsync(command.CreatorUserId, creator);
        }

        return family;
    }

    private string GenerateRandomCode()
    {
        const string chars = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
        var result = new char[6];
        for (int i = 0; i < 6; i++)
        {
            result[i] = chars[System.Security.Cryptography.RandomNumberGenerator.GetInt32(chars.Length)];
        }
        return new string(result);
    }
}
