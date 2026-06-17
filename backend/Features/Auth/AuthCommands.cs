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

/// <summary>
/// Transfere o cargo de FamilyAdmin para outro membro da família quando o admin atual sai.
/// Se não houver outros membros, deleta a família e seus logs de auditoria.
/// </summary>
public record HandleFamilyAdminTransferCommand(string LeavingUserId, string FamilyId) : ICommand;

public record ForgotPasswordCommand(string Email) : ICommand;

public record ResetPasswordCommand(string Token, string NewPassword) : ICommand<bool>;

// --- Handlers ---

public class AuthenticateUserCommandHandler : ICommandHandler<AuthenticateUserCommand, User?>
{
    private readonly IRepository<User> _userRepository;
    private readonly IMemoryCache _memoryCache;
    private readonly Microsoft.Extensions.Configuration.IConfiguration _configuration;

    public AuthenticateUserCommandHandler(
        IRepository<User> userRepository,
        IMemoryCache memoryCache,
        Microsoft.Extensions.Configuration.IConfiguration configuration)
    {
        _userRepository = userRepository;
        _memoryCache = memoryCache;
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

        var superAdminEmails = _configuration.GetSection("SuperAdminEmails").Get<List<string>>()
            ?? new List<string> { "admin@homesync.com" };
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
    private readonly IUserContext _userContext;

    public CreateProfileCommandHandler(IRepository<UserProfile> profileRepository, IUserContext userContext)
    {
        _profileRepository = profileRepository;
        _userContext = userContext;
    }

    public async Task<UserProfile> HandleAsync(CreateProfileCommand command, CancellationToken cancellationToken = default)
    {
        var profile = command.Profile;
        profile.OwnerId = _userContext.FamilyId ?? _userContext.UserId;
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

/// <summary>
/// Transfere o cargo de FamilyAdmin para o próximo membro elegível quando o admin atual sai da família.
/// Se não restar nenhum membro, deleta a família e seus logs de auditoria.
/// </summary>
public class HandleFamilyAdminTransferCommandHandler : ICommandHandler<HandleFamilyAdminTransferCommand>
{
    private readonly IRepository<User> _userRepository;
    private readonly IRepository<Family> _familyRepository;
    private readonly IRepository<FamilyAuditLog> _auditLogRepository;
    private readonly IMemoryCache _memoryCache;

    public HandleFamilyAdminTransferCommandHandler(
        IRepository<User> userRepository,
        IRepository<Family> familyRepository,
        IRepository<FamilyAuditLog> auditLogRepository,
        IMemoryCache memoryCache)
    {
        _userRepository = userRepository;
        _familyRepository = familyRepository;
        _auditLogRepository = auditLogRepository;
        _memoryCache = memoryCache;
    }

    public async Task HandleAsync(HandleFamilyAdminTransferCommand command, CancellationToken cancellationToken = default)
    {
        // Obter membros restantes da família (excluindo o usuário que está saindo)
        var remainingMembers = await _userRepository.FindAsync(
            u => u.FamilyId == command.FamilyId && u.Id != command.LeavingUserId);

        if (!remainingMembers.Any())
        {
            // Família ficou vazia — deletar família e seus logs de auditoria
            await _auditLogRepository.DeleteManyAsync(l => l.FamilyId == command.FamilyId);
            await _familyRepository.DeleteAsync(command.FamilyId);
            return;
        }

        // Verificar se já existe outro FamilyAdmin — nenhuma ação necessária
        bool hasOtherAdmin = remainingMembers.Any(m => m.Role == Roles.FamilyAdmin);
        if (hasOtherAdmin) return;

        // Promover o membro mais antigo (menor CreatedAt) para FamilyAdmin
        var nextAdmin = remainingMembers.OrderBy(m => m.CreatedAt).First();
        nextAdmin.Role = Roles.FamilyAdmin;
        if (nextAdmin.AllowedTabs == null)
        {
            nextAdmin.AllowedTabs = new List<string> { AllowedTabs.Recipes, AllowedTabs.Shopping, AllowedTabs.Pantry, AllowedTabs.Diet, AllowedTabs.Dashboard };
        }
        if (!nextAdmin.AllowedTabs.Contains(AllowedTabs.RemoveMember))
        {
            nextAdmin.AllowedTabs.Add(AllowedTabs.RemoveMember);
        }

        await _userRepository.UpdateAsync(nextAdmin.Id!, nextAdmin);
        _memoryCache.Remove(CacheKeys.GetUserPermissionsKey(nextAdmin.Id!));
    }
}

public class DeleteUserAccountCommandHandler : ICommandHandler<DeleteUserAccountCommand>
{
    private readonly IRepository<User> _userRepository;
    private readonly IRepository<Recipe> _recipeRepository;
    private readonly IRepository<PantryItem> _pantryRepository;
    private readonly IRepository<ShoppingItem> _shoppingRepository;
    private readonly IRepository<DietLog> _dietLogRepository;
    private readonly IRepository<Models.MealPlan> _mealPlanRepository;
    private readonly IRepository<UserProfile> _userProfileRepository;
    private readonly IRepository<FamilyAuditLog> _auditLogRepository;
    private readonly IMemoryCache _memoryCache;
    private readonly IMediatorBus _mediator;

    public DeleteUserAccountCommandHandler(
        IRepository<User> userRepository,
        IRepository<Recipe> recipeRepository,
        IRepository<PantryItem> pantryRepository,
        IRepository<ShoppingItem> shoppingRepository,
        IRepository<DietLog> dietLogRepository,
        IRepository<Models.MealPlan> mealPlanRepository,
        IRepository<UserProfile> userProfileRepository,
        IRepository<FamilyAuditLog> auditLogRepository,
        IMemoryCache memoryCache,
        IMediatorBus mediator)
    {
        _userRepository = userRepository;
        _recipeRepository = recipeRepository;
        _pantryRepository = pantryRepository;
        _shoppingRepository = shoppingRepository;
        _dietLogRepository = dietLogRepository;
        _mealPlanRepository = mealPlanRepository;
        _userProfileRepository = userProfileRepository;
        _auditLogRepository = auditLogRepository;
        _memoryCache = memoryCache;
        _mediator = mediator;
    }

    public async Task HandleAsync(DeleteUserAccountCommand command, CancellationToken cancellationToken = default)
    {
        var user = await _userRepository.GetByIdAsync(command.UserId);
        if (user == null) return;

        // Se for FamilyAdmin, transferir o cargo antes de sair para não deixar a família sem gestão
        if (!string.IsNullOrEmpty(user.FamilyId) && user.Role == Roles.FamilyAdmin)
        {
            await _mediator.SendAsync(new HandleFamilyAdminTransferCommand(command.UserId, user.FamilyId));
        }

        // Deletar dados pessoais do usuário (ProfileId = userId — criados antes/fora de família)
        await _recipeRepository.DeleteManyAsync(r => r.ProfileId == command.UserId);
        await _pantryRepository.DeleteManyAsync(p => p.ProfileId == command.UserId);
        await _dietLogRepository.DeleteManyAsync(d => d.ProfileId == command.UserId);
        await _mealPlanRepository.DeleteManyAsync(m => m.ProfileId == command.UserId);

        // Itens de compra com ProfileId = userId (criados fora de família)
        await _shoppingRepository.DeleteManyAsync(s => s.ProfileId == command.UserId);

        // Remover logs de auditoria que referenciam este usuário
        await _auditLogRepository.DeleteManyAsync(l => l.UserId == command.UserId);

        // Deletar o usuário e limpar cache de permissões
        await _userRepository.DeleteAsync(command.UserId);
        _memoryCache.Remove(CacheKeys.GetUserPermissionsKey(command.UserId));
    }
}

public class ForgotPasswordCommandHandler : ICommandHandler<ForgotPasswordCommand>
{
    private readonly IRepository<User> _userRepository;
    private readonly IRepository<PasswordResetToken> _resetTokenRepository;
    private readonly IEmailService _emailService;
    private readonly IConfiguration _configuration;
    private readonly ILogger<ForgotPasswordCommandHandler> _logger;

    public ForgotPasswordCommandHandler(
        IRepository<User> userRepository,
        IRepository<PasswordResetToken> resetTokenRepository,
        IEmailService emailService,
        IConfiguration configuration,
        ILogger<ForgotPasswordCommandHandler> logger)
    {
        _userRepository = userRepository;
        _resetTokenRepository = resetTokenRepository;
        _emailService = emailService;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task HandleAsync(ForgotPasswordCommand command, CancellationToken cancellationToken = default)
    {
        var cleanEmail = command.Email.ToLowerInvariant().Trim();
        var user = await _userRepository.FindOneAsync(u => u.Email.ToLower() == cleanEmail);

        // Silencioso quando o e-mail não existe — evita enumeração
        if (user == null) return;

        // Invalidar tokens anteriores pendentes do mesmo usuário
        var existing = await _resetTokenRepository.FindAsync(t => t.UserId == user.Id && !t.Used);
        foreach (var old in existing)
        {
            old.Used = true;
            await _resetTokenRepository.UpdateAsync(old.Id!, old);
        }

        // Gerar token opaco (32 bytes = 256 bits de entropia)
        var rawToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .Replace('+', '-').Replace('/', '_').TrimEnd('=');

        var tokenHash = Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(rawToken)));

        await _resetTokenRepository.CreateAsync(new PasswordResetToken
        {
            Id = Guid.NewGuid().ToString(),
            UserId = user.Id!,
            TokenHash = tokenHash,
            ExpiresAt = DateTime.UtcNow.AddHours(1),
            Used = false,
            CreatedAt = DateTime.UtcNow
        });

        var frontendBase = _configuration["Email:FrontendBaseUrl"]?.TrimEnd('/') ?? "http://localhost:5173";
        var resetLink = $"{frontendBase}/reset-password?token={Uri.EscapeDataString(rawToken)}";

        try
        {
            await _emailService.SendPasswordResetEmailAsync(user.Email, user.Name, resetLink);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Falha ao enviar e-mail de redefinição para {Email}", cleanEmail);
        }
    }
}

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
