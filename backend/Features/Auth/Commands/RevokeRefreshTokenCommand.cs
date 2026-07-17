using System;
using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;

namespace HomeSync.Api.Features.Auth.Commands;

public record RevokeRefreshTokenCommand(string Token) : ICommand;

public class RevokeRefreshTokenCommandHandler : ICommandHandler<RevokeRefreshTokenCommand>
{
    private readonly IRepository<RefreshToken> _refreshTokenRepository;

    public RevokeRefreshTokenCommandHandler(IRepository<RefreshToken> refreshTokenRepository)
    {
        _refreshTokenRepository = refreshTokenRepository;
    }

    public async Task HandleAsync(RevokeRefreshTokenCommand command, CancellationToken cancellationToken = default)
    {
        var tokenHash = Helpers.TokenHasher.Hash(command.Token);
        var stored = await _refreshTokenRepository.FindOneAsync(rt => rt.Token == tokenHash && !rt.IsRevoked);
        if (stored == null) return;
        stored.IsRevoked = true;
        _refreshTokenRepository.Update(stored.Id!, stored);
    }
}
