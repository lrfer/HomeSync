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
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace HomeSync.Api.Features.Auth.Commands;

public record AuthenticateUserCommand(string Email, string Password) : ICommand<User?>;

// --- Handlers ---

public class AuthenticateUserCommandHandler : ICommandHandler<AuthenticateUserCommand, User?>
{
    private readonly IRepository<User> _userRepository;
    private readonly IUserPermissionsCache _permissionsCache;
    private readonly Microsoft.Extensions.Configuration.IConfiguration _configuration;

    public AuthenticateUserCommandHandler(
        IRepository<User> userRepository,
        IUserPermissionsCache permissionsCache,
        Microsoft.Extensions.Configuration.IConfiguration configuration)
    {
        _userRepository = userRepository;
        _permissionsCache = permissionsCache;
        _configuration = configuration;
    }

    public async Task<User?> HandleAsync(AuthenticateUserCommand command, CancellationToken cancellationToken = default)
    {
        var cleanEmail = command.Email.ToLowerInvariant().Trim();
        var user = await _userRepository.FindOneAsync(u => u.Email.ToLower() == cleanEmail);
        
        if (user == null || string.IsNullOrEmpty(user.PasswordHash) ||
            !Helpers.PasswordHasher.VerifyPassword(command.Password, user.PasswordHash))
        {
            return null;
        }

        // Fallback VAZIO (não 'admin@homesync.com'): config ausente/errada NÃO deve auto-promover
        // um e-mail conhecido a SystemAdmin no login. Em prod o SuperAdminEmails vem do ambiente.
        var superAdminEmails = _configuration.GetSection("SuperAdminEmails").Get<List<string>>()
            ?? new List<string>();
        bool isSuperAdminEmail = superAdminEmails.Contains(cleanEmail, StringComparer.OrdinalIgnoreCase);

        if (isSuperAdminEmail && (user.Role != Roles.SystemAdmin || user.AllowedTabs == null || !user.AllowedTabs.Contains(AllowedTabs.RemoveMember)))
        {
            user.Role = Roles.SystemAdmin;
            if (user.AllowedTabs == null)
            {
                user.AllowedTabs = new List<string>();
            }
            if (!user.AllowedTabs.Contains(AllowedTabs.RemoveMember))
            {
                user.AllowedTabs.Add(AllowedTabs.RemoveMember);
            }
            _userRepository.Update(user.Id!, user);
            await _permissionsCache.InvalidateAsync(user.Id!, cancellationToken);
        }

        return user;
    }
}
