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

    public ChangePasswordCommandHandler(IRepository<User> userRepository)
    {
        _userRepository = userRepository;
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
        await _userRepository.UpdateAsync(command.UserId, user, cancellationToken);
    }
}
