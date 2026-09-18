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
using Microsoft.Extensions.Logging;
using HomeSync.Api.Architecture.Security;

namespace HomeSync.Api.Features.Auth.Commands;

/// <param name="Password">Nulo para conta criada pelo login com Google (sem senha local; pode
/// definir uma depois por "esqueci a senha").</param>
/// <param name="GoogleSubject">Claim <c>sub</c> da conta Google vinculada, quando criada por ela.</param>
public record CreateUserCommand(
    string Email, string Name, string? Password, string? FamilyCode,
    string? GoogleSubject = null, string? PictureUrl = null) : ICommand<User>;

public class CreateUserCommandHandler : ICommandHandler<CreateUserCommand, User>
{
    private readonly IRepository<User> _userRepository;
    private readonly ISuperAdminPolicy _superAdminPolicy;
    private readonly IMediatorBus _mediator;

    public CreateUserCommandHandler(IRepository<User> userRepository, ISuperAdminPolicy superAdminPolicy, IMediatorBus mediator)
    {
        _userRepository = userRepository;
        _superAdminPolicy = superAdminPolicy;
        _mediator = mediator;
    }

    public async Task<User> HandleAsync(CreateUserCommand command, CancellationToken cancellationToken = default)
    {
        var cleanEmail = command.Email.ToLowerInvariant().Trim();
            
        bool isSuperAdminEmail = _superAdminPolicy.IsSuperAdmin(cleanEmail);

        string? familyId = null;
        if (!string.IsNullOrEmpty(command.FamilyCode))
        {
            var matchedFamily = await _mediator.QueryAsync(new GetFamilyByCodeQuery(command.FamilyCode.Trim()));
            if (matchedFamily == null)
            {
                throw new Exceptions.BadRequestException("error.invalidFamilyCode");
            }
            familyId = matchedFamily.Id;
        }

        var passwordHash = command.Password == null ? null : Helpers.PasswordHasher.HashPassword(command.Password);

        var user = new User
        {
            Email = cleanEmail,
            Name = string.IsNullOrEmpty(command.Name) ? cleanEmail.Split('@')[0] : command.Name,
            PictureUrl = command.PictureUrl,
            GoogleSubject = command.GoogleSubject,
            Role = isSuperAdminEmail ? Roles.SystemAdmin : Roles.Member,
            PasswordHash = passwordHash,
            FamilyId = familyId,
            AllowedTabs = isSuperAdminEmail
                ? new List<string> { AllowedTabs.Recipes, AllowedTabs.Shopping, AllowedTabs.Pantry, AllowedTabs.Diet, AllowedTabs.Dashboard, AllowedTabs.RemoveMember }
                : new List<string> { AllowedTabs.Recipes, AllowedTabs.Shopping, AllowedTabs.Pantry, AllowedTabs.Diet, AllowedTabs.Dashboard },
            CreatedAt = DateTime.UtcNow
        };

        return await _userRepository.CreateAsync(user);
    }
}
