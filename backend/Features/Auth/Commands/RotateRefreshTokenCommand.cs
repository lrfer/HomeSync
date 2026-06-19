using System;
using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;

namespace HomeSync.Api.Features.Auth.Commands;

public record RotateRefreshTokenResult(string NewRefreshToken, User User);

public record RotateRefreshTokenCommand(string OldToken) : ICommand<RotateRefreshTokenResult>;

public class RotateRefreshTokenCommandHandler : ICommandHandler<RotateRefreshTokenCommand, RotateRefreshTokenResult>
{
    private readonly IRepository<RefreshToken> _refreshTokenRepository;
    private readonly IRepository<User> _userRepository;
    private readonly ITokenService _tokenService;

    public RotateRefreshTokenCommandHandler(
        IRepository<RefreshToken> refreshTokenRepository,
        IRepository<User> userRepository,
        ITokenService tokenService)
    {
        _refreshTokenRepository = refreshTokenRepository;
        _userRepository = userRepository;
        _tokenService = tokenService;
    }

    public async Task<RotateRefreshTokenResult> HandleAsync(RotateRefreshTokenCommand command, CancellationToken cancellationToken = default)
    {
        var stored = await _refreshTokenRepository.FindOneAsync(rt => rt.Token == command.OldToken && !rt.IsRevoked);
        if (stored == null || stored.ExpiresAt <= DateTime.UtcNow)
            throw new Exceptions.UnauthorizedException("Refresh token inválido ou expirado.");

        var user = await _userRepository.GetByIdAsync(stored.UserId);
        if (user == null)
            throw new Exceptions.UnauthorizedException("Usuário não encontrado.");

        stored.IsRevoked = true;
        await _refreshTokenRepository.UpdateAsync(stored.Id!, stored);

        var newTokenString = _tokenService.GenerateRefreshToken();
        await _refreshTokenRepository.CreateAsync(new RefreshToken
        {
            Id = Guid.NewGuid().ToString(),
            UserId = user.Id!,
            Token = newTokenString,
            ExpiresAt = DateTime.UtcNow.AddDays(30),
            CreatedAt = DateTime.UtcNow
        });

        return new RotateRefreshTokenResult(newTokenString, user);
    }
}
