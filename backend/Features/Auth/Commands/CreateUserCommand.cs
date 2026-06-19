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

public record CreateUserCommand(string Email, string Name, string PasswordHash, string? FamilyId) : ICommand<User>;

public class CreateUserCommandHandler : ICommandHandler<CreateUserCommand, User>
{
    private readonly IRepository<User> _userRepository;
    private readonly IConfiguration _configuration;

    public CreateUserCommandHandler(IRepository<User> userRepository, IConfiguration configuration)
    {
        _userRepository = userRepository;
        _configuration = configuration;
    }

    public async Task<User> HandleAsync(CreateUserCommand command, CancellationToken cancellationToken = default)
    {
        var cleanEmail = command.Email.ToLowerInvariant().Trim();
        var superAdminEmails = _configuration.GetSection("SuperAdminEmails").Get<List<string>>()
            ?? new List<string> { "admin@homesync.com" };
            
        bool isSuperAdminEmail = superAdminEmails.Contains(cleanEmail, StringComparer.OrdinalIgnoreCase);

        var user = new User
        {
            Email = cleanEmail,
            Name = string.IsNullOrEmpty(command.Name) ? cleanEmail.Split('@')[0] : command.Name,
            PictureUrl = null,
            Role = isSuperAdminEmail ? Roles.SystemAdmin : Roles.Member,
            PasswordHash = command.PasswordHash,
            FamilyId = command.FamilyId,
            AllowedTabs = isSuperAdminEmail
                ? new List<string> { AllowedTabs.Recipes, AllowedTabs.Shopping, AllowedTabs.Pantry, AllowedTabs.Diet, AllowedTabs.Dashboard, AllowedTabs.RemoveMember }
                : new List<string> { AllowedTabs.Recipes, AllowedTabs.Shopping, AllowedTabs.Pantry, AllowedTabs.Diet, AllowedTabs.Dashboard },
            CreatedAt = DateTime.UtcNow
        };

        return await _userRepository.CreateAsync(user);
    }
}
