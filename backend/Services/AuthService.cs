using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using MongoDB.Driver;
using Microsoft.Extensions.Caching.Memory;

namespace HomeSync.Api.Services;

public class AuthService : IAuthService
{
    private readonly IRepository<User> _userRepository;
    private readonly IRepository<Family> _familyRepository;
    private readonly IMemoryCache _memoryCache;

    public AuthService(
        IRepository<User> userRepository, 
        IRepository<Family> familyRepository,
        IMemoryCache memoryCache)
    {
        _userRepository = userRepository;
        _familyRepository = familyRepository;
        _memoryCache = memoryCache;
    }

    public async Task<User?> GetUserByIdAsync(string id) =>
        await _userRepository.GetByIdAsync(id);

    public async Task<User?> GetUserByEmailAsync(string email)
    {
        var cleanEmail = email.ToLowerInvariant().Trim();
        var filter = Builders<User>.Filter.Regex(u => u.Email, new MongoDB.Bson.BsonRegularExpression($"^{System.Text.RegularExpressions.Regex.Escape(cleanEmail)}$", "i"));
        return await _userRepository.FindOneAsync(filter);
    }

    public async Task<User> CreateUserAsync(User user)
    {
        user.Email = user.Email.ToLowerInvariant().Trim();
        user.CreatedAt = DateTime.UtcNow;
        return await _userRepository.CreateAsync(user);
    }

    public async Task UpdateUserAsync(string id, User user) =>
        await _userRepository.UpdateAsync(id, user);

    public async Task<List<User>> GetFamilyMembersAsync(string familyId) =>
        await _userRepository.FindAsync(u => u.FamilyId == familyId);

    public async Task<Family?> GetFamilyByIdAsync(string id) =>
        await _familyRepository.GetByIdAsync(id);

    public async Task<Family?> GetFamilyByCodeAsync(string code) =>
        await _familyRepository.FindOneAsync(f => f.FamilyCode == code.ToUpperInvariant().Trim());

    public async Task<Family> CreateFamilyAsync(string name, string creatorUserId)
    {
        string code;
        do
        {
            code = GenerateRandomCode();
        } while (await GetFamilyByCodeAsync(code) != null);

        var family = new Family
        {
            Name = name,
            CreatorUserId = creatorUserId,
            FamilyCode = code,
            CreatedAt = DateTime.UtcNow
        };
        await _familyRepository.CreateAsync(family);
        
        // Update creator's family membership and role
        var creator = await GetUserByIdAsync(creatorUserId);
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
            await UpdateUserAsync(creatorUserId, creator);
        }

        return family;
    }

    public async Task<bool> JoinFamilyAsync(string userId, string code)
    {
        var family = await GetFamilyByCodeAsync(code);
        if (family == null) return false;

        var user = await GetUserByIdAsync(userId);
        if (user == null) return false;

        user.FamilyId = family.Id;
        user.Role = Roles.Member;
        await UpdateUserAsync(userId, user);
        return true;
    }

    public async Task<List<User>> GetAllUsersAsync() =>
        await _userRepository.GetAllAsync();

    public async Task<List<Family>> GetAllFamiliesAsync() =>
        await _familyRepository.GetAllAsync();

    public async Task DeleteUserAsync(string id) =>
        await _userRepository.DeleteAsync(id);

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

    public async Task<User?> AuthenticateAsync(string email, string password)
    {
        var user = await GetUserByEmailAsync(email);
        if (user == null || string.IsNullOrEmpty(user.PasswordHash) ||
            !Helpers.PasswordHasher.VerifyPassword(password, user.PasswordHash))
        {
            return null;
        }

        var cleanEmail = email.ToLowerInvariant().Trim();
        bool isSuperAdminEmail = cleanEmail == "admin@homesync.com" || cleanEmail == "lr_fernando@hotmail.com";
        if (isSuperAdminEmail && user.Role != Roles.SystemAdmin)
        {
            user.Role = Roles.SystemAdmin;
            await UpdateUserAsync(user.Id!, user);
            _memoryCache.Remove(CacheKeys.GetUserPermissionsKey(user.Id!));
        }

        return user;
    }

    public async Task UpdateMemberRoleAsync(string requestingUserId, string targetUserId, DTOs.Requests.UpdateMemberRequest request)
    {
        if (string.IsNullOrEmpty(requestingUserId))
        {
            throw new Exceptions.BadRequestException("Identificação do solicitante é necessária.");
        }

        var requester = await GetUserByIdAsync(requestingUserId);
        if (requester == null)
        {
            throw new Exceptions.NotFoundException("Usuário solicitante não encontrado.");
        }

        var user = await GetUserByIdAsync(targetUserId);
        if (user == null)
        {
            throw new Exceptions.NotFoundException("Usuário a ser editado não encontrado.");
        }

        if (requester.Role == Roles.SystemAdmin)
        {
            user.Role = request.Role;
            user.AllowedTabs = request.AllowedTabs;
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

            user.Role = request.Role;
            user.AllowedTabs = nextTabs;
        }
        else
        {
            throw new Exceptions.ForbiddenException("Você não tem permissão para alterar cargos ou permissões.");
        }

        await UpdateUserAsync(targetUserId, user);

        var cacheEntryOptions = new MemoryCacheEntryOptions()
            .SetAbsoluteExpiration(TimeSpan.FromMinutes(30));
        _memoryCache.Set(CacheKeys.GetUserPermissionsKey(targetUserId), (user.Role, user.AllowedTabs), cacheEntryOptions);
    }
}
