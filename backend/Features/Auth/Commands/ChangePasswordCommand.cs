using System;
using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.DTOs.Requests;

namespace HomeSync.Api.Features.Auth.Commands;

public record ChangePasswordCommand(string UserId, ChangePasswordRequest Request) : ICommand;

public class ChangePasswordCommandHandler : ICommandHandler<ChangePasswordCommand>
{
    private readonly IRepository<User> _userRepository;
    private readonly IRepository<RefreshToken> _refreshTokenRepository;

    public ChangePasswordCommandHandler(IRepository<User> userRepository, IRepository<RefreshToken> refreshTokenRepository)
    {
        _userRepository = userRepository;
        _refreshTokenRepository = refreshTokenRepository;
    }

    public async Task HandleAsync(ChangePasswordCommand command, CancellationToken cancellationToken = default)
    {
        var user = await _userRepository.GetByIdAsync(command.UserId, cancellationToken);
        if (user == null)
        {
            throw new Exceptions.NotFoundException("error.userNotFound");
        }

        if (string.IsNullOrEmpty(user.PasswordHash) || !Helpers.PasswordHasher.VerifyPassword(command.Request.CurrentPassword, user.PasswordHash))
        {
            throw new Exceptions.BadRequestException("error.currentPasswordIncorrect");
        }

        user.PasswordHash = Helpers.PasswordHasher.HashPassword(command.Request.NewPassword);
        _userRepository.Update(command.UserId, user);

        // Troca de senha revoga todos os refresh tokens (força novo login em todos os dispositivos),
        // igual ao reset — sem isto, um token roubado seguiria válido por 30 dias após a troca.
        var refreshTokens = await _refreshTokenRepository.FindAsync(rt => rt.UserId == command.UserId && !rt.IsRevoked, cancellationToken);
        foreach (var rt in refreshTokens)
        {
            rt.IsRevoked = true;
            _refreshTokenRepository.Update(rt.Id!, rt);
        }
    }
}
