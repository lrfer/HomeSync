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
    private readonly IUnitOfWork _unitOfWork;

    public RotateRefreshTokenCommandHandler(
        IRepository<RefreshToken> refreshTokenRepository,
        IRepository<User> userRepository,
        ITokenService tokenService,
        IUnitOfWork unitOfWork)
    {
        _refreshTokenRepository = refreshTokenRepository;
        _userRepository = userRepository;
        _tokenService = tokenService;
        _unitOfWork = unitOfWork;
    }

    public async Task<RotateRefreshTokenResult> HandleAsync(RotateRefreshTokenCommand command, CancellationToken cancellationToken = default)
    {
        var oldTokenHash = Helpers.TokenHasher.Hash(command.OldToken);
        var stored = await _refreshTokenRepository.FindOneAsync(rt => rt.Token == oldTokenHash, cancellationToken);
        if (stored == null)
            throw new Exceptions.UnauthorizedException("error.invalidOrExpiredRefreshToken");

        // R17-B3: detecção de reuso. Um token JÁ revogado sendo reapresentado indica replay
        // (rotação já consumida ou token vazado). Revoga toda a cadeia ativa do usuário para
        // invalidar sessões possivelmente comprometidas — não só rejeita este request.
        if (stored.IsRevoked)
        {
            await RevokeAllActiveTokensAsync(stored.UserId, cancellationToken);
            // Persiste a revogação AGORA: o MediatorBus só faz commit se o handler retornar sem
            // exceção, e vamos lançar logo abaixo. Sem este commit a cadeia continuaria válida.
            await _unitOfWork.CommitAsync(cancellationToken);
            throw new Exceptions.UnauthorizedException("error.refreshTokenReuseDetected");
        }

        if (stored.ExpiresAt <= DateTime.UtcNow)
            throw new Exceptions.UnauthorizedException("error.invalidOrExpiredRefreshToken");

        var user = await _userRepository.GetByIdAsync(stored.UserId, cancellationToken);
        if (user == null)
            throw new Exceptions.UnauthorizedException("error.userNotFound");

        stored.IsRevoked = true;
        _refreshTokenRepository.Update(stored.Id!, stored);

        var newTokenString = _tokenService.GenerateRefreshToken();
        await _refreshTokenRepository.CreateAsync(new RefreshToken
        {
            Id = Guid.NewGuid().ToString(),
            UserId = user.Id!,
            Token = Helpers.TokenHasher.Hash(newTokenString), // guarda HASH; o bruto só vai ao cliente
            ExpiresAt = DateTime.UtcNow.AddDays(30),
            CreatedAt = DateTime.UtcNow
        }, cancellationToken);

        return new RotateRefreshTokenResult(newTokenString, user);
    }

    private async Task RevokeAllActiveTokensAsync(string userId, CancellationToken cancellationToken)
    {
        var active = await _refreshTokenRepository.FindAsync(rt => rt.UserId == userId && !rt.IsRevoked, cancellationToken);
        foreach (var token in active)
        {
            token.IsRevoked = true;
            _refreshTokenRepository.Update(token.Id!, token);
        }
    }
}
