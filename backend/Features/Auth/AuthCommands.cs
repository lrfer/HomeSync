using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.DTOs.Requests;
using Microsoft.Extensions.Caching.Memory;

namespace HomeSync.Api.Features.Auth;

// --- Commands ---

public record AuthenticateUserCommand(string Email, string Password) : ICommand<User?>;

public record CreateUserCommand(User User) : ICommand<User>;

public record UpdateUserCommand(string Id, User User) : ICommand;

public record DeleteUserCommand(string Id) : ICommand;

public record CreateFamilyCommand(string Name, string CreatorUserId) : ICommand<Family>;

public record JoinFamilyCommand(string UserId, string Code) : ICommand<bool>;

public record UpdateMemberRoleCommand(string RequestingUserId, string TargetUserId, UpdateMemberRequest Request) : ICommand;

public record CreateProfileCommand(UserProfile Profile) : ICommand<UserProfile>;

public record UpdateProfileCommand(string Id, UserProfile Profile) : ICommand;

public record DeleteProfileCommand(string Id) : ICommand;

public record DeleteUserAccountCommand(string UserId) : ICommand;

// --- Handlers ---

public class AuthenticateUserCommandHandler : ICommandHandler<AuthenticateUserCommand, User?>
{
    private readonly IRepository<User> _userRepository;
    private readonly IMemoryCache _memoryCache;

    public AuthenticateUserCommandHandler(IRepository<User> userRepository, IMemoryCache memoryCache)
    {
        _userRepository = userRepository;
        _memoryCache = memoryCache;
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

        bool isSuperAdminEmail = cleanEmail == "admin@homesync.com" || cleanEmail == "lr_fernando@hotmail.com";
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
            await _userRepository.UpdateAsync(user.Id!, user);
            _memoryCache.Remove(CacheKeys.GetUserPermissionsKey(user.Id!));
        }

        return user;
    }
}

public class CreateUserCommandHandler : ICommandHandler<CreateUserCommand, User>
{
    private readonly IRepository<User> _userRepository;

    public CreateUserCommandHandler(IRepository<User> userRepository)
    {
        _userRepository = userRepository;
    }

    public async Task<User> HandleAsync(CreateUserCommand command, CancellationToken cancellationToken = default)
    {
        var user = command.User;
        user.Email = user.Email.ToLowerInvariant().Trim();
        user.CreatedAt = DateTime.UtcNow;
        return await _userRepository.CreateAsync(user);
    }
}

public class UpdateUserCommandHandler : ICommandHandler<UpdateUserCommand>
{
    private readonly IRepository<User> _userRepository;

    public UpdateUserCommandHandler(IRepository<User> userRepository)
    {
        _userRepository = userRepository;
    }

    public async Task HandleAsync(UpdateUserCommand command, CancellationToken cancellationToken = default)
    {
        await _userRepository.UpdateAsync(command.Id, command.User);
    }
}

public class DeleteUserCommandHandler : ICommandHandler<DeleteUserCommand>
{
    private readonly IRepository<User> _userRepository;

    public DeleteUserCommandHandler(IRepository<User> userRepository)
    {
        _userRepository = userRepository;
    }

    public async Task HandleAsync(DeleteUserCommand command, CancellationToken cancellationToken = default)
    {
        await _userRepository.DeleteAsync(command.Id);
    }
}

public class CreateFamilyCommandHandler : ICommandHandler<CreateFamilyCommand, Family>
{
    private readonly IRepository<Family> _familyRepository;
    private readonly IRepository<User> _userRepository;

    public CreateFamilyCommandHandler(IRepository<Family> familyRepository, IRepository<User> userRepository)
    {
        _familyRepository = familyRepository;
        _userRepository = userRepository;
    }

    public async Task<Family> HandleAsync(CreateFamilyCommand command, CancellationToken cancellationToken = default)
    {
        string code;
        do
        {
            code = GenerateRandomCode();
        } while (await _familyRepository.FindOneAsync(f => f.FamilyCode == code) != null);

        var family = new Family
        {
            Name = command.Name,
            CreatorUserId = command.CreatorUserId,
            FamilyCode = code,
            CreatedAt = DateTime.UtcNow
        };
        await _familyRepository.CreateAsync(family);
        
        var creator = await _userRepository.GetByIdAsync(command.CreatorUserId);
        if (creator != null)
        {
            creator.FamilyId = family.Id;
            creator.Role = Roles.FamilyAdmin;
            if (creator.AllowedTabs == null)
            {
                creator.AllowedTabs = new List<string>();
            }
            if (!creator.AllowedTabs.Contains(AllowedTabs.RemoveMember))
            {
                creator.AllowedTabs.Add(AllowedTabs.RemoveMember);
            }
            await _userRepository.UpdateAsync(command.CreatorUserId, creator);
        }

        return family;
    }

    private string GenerateRandomCode()
    {
        const string chars = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
        var result = new char[6];
        for (int i = 0; i < 6; i++)
        {
            result[i] = chars[System.Security.Cryptography.RandomNumberGenerator.GetInt32(chars.Length)];
        }
        return new string(result);
    }
}

public class JoinFamilyCommandHandler : ICommandHandler<JoinFamilyCommand, bool>
{
    private readonly IRepository<Family> _familyRepository;
    private readonly IRepository<User> _userRepository;

    public JoinFamilyCommandHandler(IRepository<Family> familyRepository, IRepository<User> userRepository)
    {
        _familyRepository = familyRepository;
        _userRepository = userRepository;
    }

    public async Task<bool> HandleAsync(JoinFamilyCommand command, CancellationToken cancellationToken = default)
    {
        var codeClean = command.Code.ToUpperInvariant().Trim();
        var family = await _familyRepository.FindOneAsync(f => f.FamilyCode == codeClean);
        if (family == null) return false;

        var user = await _userRepository.GetByIdAsync(command.UserId);
        if (user == null) return false;

        user.FamilyId = family.Id;
        user.Role = Roles.Member;
        await _userRepository.UpdateAsync(command.UserId, user);
        return true;
    }
}

public class UpdateMemberRoleCommandHandler : ICommandHandler<UpdateMemberRoleCommand>
{
    private readonly IRepository<User> _userRepository;
    private readonly IMemoryCache _memoryCache;

    public UpdateMemberRoleCommandHandler(IRepository<User> userRepository, IMemoryCache memoryCache)
    {
        _userRepository = userRepository;
        _memoryCache = memoryCache;
    }

    public async Task HandleAsync(UpdateMemberRoleCommand command, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(command.RequestingUserId))
        {
            throw new Exceptions.BadRequestException("Identificação do solicitante é necessária.");
        }

        var requester = await _userRepository.GetByIdAsync(command.RequestingUserId);
        if (requester == null)
        {
            throw new Exceptions.NotFoundException("Usuário solicitante não encontrado.");
        }

        var user = await _userRepository.GetByIdAsync(command.TargetUserId);
        if (user == null)
        {
            throw new Exceptions.NotFoundException("Usuário a ser editado não encontrado.");
        }

        var request = command.Request;

        if (requester.Role == Roles.SystemAdmin)
        {
            user.UpdatePrivileges(request.Role, request.AllowedTabs);
        }
        else if (requester.Role == Roles.FamilyAdmin)
        {
            if (user.FamilyId != requester.FamilyId)
            {
                throw new Exceptions.ForbiddenException("Você só pode gerenciar membros da sua própria família.");
            }

            if (request.Role == Roles.SystemAdmin || user.Role == Roles.SystemAdmin)
            {
                throw new Exceptions.ForbiddenException("Apenas Administradores do Sistema podem gerenciar cargos de SystemAdmin.");
            }

            bool isTransitioningToFamilyAdmin = user.Role != Roles.FamilyAdmin && request.Role == Roles.FamilyAdmin;

            var nextTabs = request.AllowedTabs;
            if (isTransitioningToFamilyAdmin)
            {
                if (!nextTabs.Contains(AllowedTabs.Recipes))
                {
                    nextTabs.Add(AllowedTabs.Recipes);
                }
                if (!nextTabs.Contains(AllowedTabs.RemoveMember))
                {
                    nextTabs.Add(AllowedTabs.RemoveMember);
                }
            }
            else
            {
                bool targetHadRemoveMember = user.AllowedTabs.Contains(AllowedTabs.RemoveMember);
                bool requestHasRemoveMember = nextTabs.Contains(AllowedTabs.RemoveMember);

                if (targetHadRemoveMember != requestHasRemoveMember)
                {
                    throw new Exceptions.ForbiddenException("Apenas Administradores do Sistema podem conceder ou revogar a permissão de remover membros.");
                }
            }

            user.UpdatePrivileges(request.Role, nextTabs);
        }
        else
        {
            throw new Exceptions.ForbiddenException("Você não tem permissão para alterar cargos ou permissões.");
        }

        await _userRepository.UpdateAsync(command.TargetUserId, user);

        var cacheEntryOptions = new MemoryCacheEntryOptions()
            .SetAbsoluteExpiration(TimeSpan.FromMinutes(30));
        _memoryCache.Set(CacheKeys.GetUserPermissionsKey(command.TargetUserId), (user.Role, user.AllowedTabs), cacheEntryOptions);
    }
}

public class CreateProfileCommandHandler : ICommandHandler<CreateProfileCommand, UserProfile>
{
    private readonly IRepository<UserProfile> _profileRepository;

    public CreateProfileCommandHandler(IRepository<UserProfile> profileRepository)
    {
        _profileRepository = profileRepository;
    }

    public async Task<UserProfile> HandleAsync(CreateProfileCommand command, CancellationToken cancellationToken = default)
    {
        var profile = command.Profile;
        profile.CreatedAt = DateTime.UtcNow;
        await _profileRepository.CreateAsync(profile);
        return profile;
    }
}

public class UpdateProfileCommandHandler : ICommandHandler<UpdateProfileCommand>
{
    private readonly IRepository<UserProfile> _profileRepository;

    public UpdateProfileCommandHandler(IRepository<UserProfile> profileRepository)
    {
        _profileRepository = profileRepository;
    }

    public async Task HandleAsync(UpdateProfileCommand command, CancellationToken cancellationToken = default)
    {
        await _profileRepository.UpdateAsync(command.Id, command.Profile);
    }
}

public class DeleteProfileCommandHandler : ICommandHandler<DeleteProfileCommand>
{
    private readonly IRepository<UserProfile> _profileRepository;

    public DeleteProfileCommandHandler(IRepository<UserProfile> profileRepository)
    {
        _profileRepository = profileRepository;
    }

    public async Task HandleAsync(DeleteProfileCommand command, CancellationToken cancellationToken = default)
    {
        await _profileRepository.DeleteAsync(command.Id);
    }
}

public class DeleteUserAccountCommandHandler : ICommandHandler<DeleteUserAccountCommand>
{
    private readonly IRepository<User> _userRepository;
    private readonly IRepository<Recipe> _recipeRepository;
    private readonly IRepository<PantryItem> _pantryRepository;
    private readonly IRepository<ShoppingItem> _shoppingRepository;
    private readonly IRepository<DietLog> _dietLogRepository;
    private readonly IMemoryCache _memoryCache;

    public DeleteUserAccountCommandHandler(
        IRepository<User> userRepository,
        IRepository<Recipe> recipeRepository,
        IRepository<PantryItem> pantryRepository,
        IRepository<ShoppingItem> shoppingRepository,
        IRepository<DietLog> dietLogRepository,
        IMemoryCache memoryCache)
    {
        _userRepository = userRepository;
        _recipeRepository = recipeRepository;
        _pantryRepository = pantryRepository;
        _shoppingRepository = shoppingRepository;
        _dietLogRepository = dietLogRepository;
        _memoryCache = memoryCache;
    }

    public async Task HandleAsync(DeleteUserAccountCommand command, CancellationToken cancellationToken = default)
    {
        await _recipeRepository.DeleteManyAsync(r => r.ProfileId == command.UserId);
        await _pantryRepository.DeleteManyAsync(p => p.ProfileId == command.UserId);
        await _shoppingRepository.DeleteManyAsync(s => s.ProfileId == command.UserId);
        await _dietLogRepository.DeleteManyAsync(d => d.ProfileId == command.UserId);

        await _userRepository.DeleteAsync(command.UserId);
        _memoryCache.Remove(CacheKeys.GetUserPermissionsKey(command.UserId));
    }
}
