using System;
using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;

namespace HomeSync.Api.Features.Auth.Commands;

public record IssueRefreshTokenCommand(string UserId) : ICommand<string>;

public class IssueRefreshTokenCommandHandler : ICommandHandler<IssueRefreshTokenCommand, string>
{
    private readonly IRepository<RefreshToken> _refreshTokenRepository;
    private readonly ITokenService _tokenService;

    public IssueRefreshTokenCommandHandler(IRepository<RefreshToken> refreshTokenRepository, ITokenService tokenService)
    {
        _refreshTokenRepository = refreshTokenRepository;
        _tokenService = tokenService;
    }

    public async Task<string> HandleAsync(IssueRefreshTokenCommand command, CancellationToken cancellationToken = default)
    {
        var tokenString = _tokenService.GenerateRefreshToken();
        await _refreshTokenRepository.CreateAsync(new RefreshToken
        {
            Id = Guid.NewGuid().ToString(),
            UserId = command.UserId,
            Token = Helpers.TokenHasher.Hash(tokenString), // guarda HASH; o bruto só vai ao cliente
            ExpiresAt = DateTime.UtcNow.AddDays(30),
            CreatedAt = DateTime.UtcNow
        });
        return tokenString;
    }
}
