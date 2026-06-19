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

public record ResetPasswordCommand(string Token, string NewPassword) : ICommand<bool>;

public class ResetPasswordCommandHandler : ICommandHandler<ResetPasswordCommand, bool>
{
    private readonly IRepository<User> _userRepository;
    private readonly IRepository<PasswordResetToken> _resetTokenRepository;
    private readonly IRepository<Models.RefreshToken> _refreshTokenRepository;

    public ResetPasswordCommandHandler(
        IRepository<User> userRepository,
        IRepository<PasswordResetToken> resetTokenRepository,
        IRepository<Models.RefreshToken> refreshTokenRepository)
    {
        _userRepository = userRepository;
        _resetTokenRepository = resetTokenRepository;
        _refreshTokenRepository = refreshTokenRepository;
    }

    public async Task<bool> HandleAsync(ResetPasswordCommand command, CancellationToken cancellationToken = default)
    {
        var tokenHash = Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(command.Token)));

        var stored = await _resetTokenRepository.FindOneAsync(
            t => t.TokenHash == tokenHash && !t.Used && t.ExpiresAt > DateTime.UtcNow);

        if (stored == null) return false;

        var user = await _userRepository.GetByIdAsync(stored.UserId);
        if (user == null) return false;

        user.PasswordHash = Helpers.PasswordHasher.HashPassword(command.NewPassword);
        await _userRepository.UpdateAsync(user.Id!, user);

        // Marcar token como usado
        stored.Used = true;
        await _resetTokenRepository.UpdateAsync(stored.Id!, stored);

        // Revogar todos os refresh tokens do usuário (força novo login)
        var refreshTokens = await _refreshTokenRepository.FindAsync(rt => rt.UserId == user.Id && !rt.IsRevoked);
        foreach (var rt in refreshTokens)
        {
            rt.IsRevoked = true;
            await _refreshTokenRepository.UpdateAsync(rt.Id!, rt);
        }

        return true;
    }
}
