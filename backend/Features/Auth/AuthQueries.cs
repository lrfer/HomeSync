using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;

namespace HomeSync.Api.Features.Auth;

// --- Queries ---

public record GetUserByIdQuery(string Id) : IQuery<User?>;

public record GetUserByEmailQuery(string Email) : IQuery<User?>;

public record GetFamilyMembersQuery(string FamilyId) : IQuery<List<User>>;

public record GetFamilyByIdQuery(string Id) : IQuery<Family?>;

public record GetFamilyByCodeQuery(string Code) : IQuery<Family?>;

public record GetAllUsersQuery : IQuery<List<User>>;

public record GetAllFamiliesQuery : IQuery<List<Family>>;

public record GetAllProfilesQuery : IQuery<List<UserProfile>>;

public record GetProfileByIdQuery(string Id) : IQuery<UserProfile?>;

// Leitura de perfil ESCOPADA por dono (usada pelos endpoints do ProfilesController).
// A GetProfileByIdQuery "crua" acima é mantida sem escopo porque o PermissionMiddleware
// precisa do OwnerId real para a própria validação — não pode ser filtrada pelo chamador.
public record GetOwnedProfileByIdQuery(string Id) : IQuery<UserProfile?>;

public record ExportUserDataQuery(string UserId) : IQuery<object>;

// --- Handlers ---

public class GetUserByIdQueryHandler : IQueryHandler<GetUserByIdQuery, User?>
{
    private readonly IRepository<User> _userRepository;

    public GetUserByIdQueryHandler(IRepository<User> userRepository)
    {
        _userRepository = userRepository;
    }

    public async Task<User?> HandleAsync(GetUserByIdQuery query, CancellationToken cancellationToken = default)
    {
        return await _userRepository.GetByIdAsync(query.Id, cancellationToken);
    }
}

public class GetUserByEmailQueryHandler : IQueryHandler<GetUserByEmailQuery, User?>
{
    private readonly IRepository<User> _userRepository;

    public GetUserByEmailQueryHandler(IRepository<User> userRepository)
    {
        _userRepository = userRepository;
    }

    public async Task<User?> HandleAsync(GetUserByEmailQuery query, CancellationToken cancellationToken = default)
    {
        var cleanEmail = query.Email.ToLowerInvariant().Trim();
        return await _userRepository.FindOneAsync(u => u.Email.ToLower() == cleanEmail, cancellationToken);
    }
}

public class GetFamilyMembersQueryHandler : IQueryHandler<GetFamilyMembersQuery, List<User>>
{
    private readonly IRepository<User> _userRepository;

    public GetFamilyMembersQueryHandler(IRepository<User> userRepository)
    {
        _userRepository = userRepository;
    }

    public async Task<List<User>> HandleAsync(GetFamilyMembersQuery query, CancellationToken cancellationToken = default)
    {
        return await _userRepository.FindReadOnlyAsync(u => u.FamilyId == query.FamilyId, cancellationToken);
    }
}

public class GetFamilyByIdQueryHandler : IQueryHandler<GetFamilyByIdQuery, Family?>
{
    private readonly IRepository<Family> _familyRepository;

    public GetFamilyByIdQueryHandler(IRepository<Family> familyRepository)
    {
        _familyRepository = familyRepository;
    }

    public async Task<Family?> HandleAsync(GetFamilyByIdQuery query, CancellationToken cancellationToken = default)
    {
        return await _familyRepository.GetByIdAsync(query.Id, cancellationToken);
    }
}

public class GetFamilyByCodeQueryHandler : IQueryHandler<GetFamilyByCodeQuery, Family?>
{
    private readonly IRepository<Family> _familyRepository;

    public GetFamilyByCodeQueryHandler(IRepository<Family> familyRepository)
    {
        _familyRepository = familyRepository;
    }

    public async Task<Family?> HandleAsync(GetFamilyByCodeQuery query, CancellationToken cancellationToken = default)
    {
        var cleanCode = query.Code.ToUpperInvariant().Trim();
        return await _familyRepository.FindOneAsync(f => f.FamilyCode == cleanCode, cancellationToken);
    }
}

public class GetAllUsersQueryHandler : IQueryHandler<GetAllUsersQuery, List<User>>
{
    private readonly IRepository<User> _userRepository;

    public GetAllUsersQueryHandler(IRepository<User> userRepository)
    {
        _userRepository = userRepository;
    }

    public async Task<List<User>> HandleAsync(GetAllUsersQuery query, CancellationToken cancellationToken = default)
    {
        return await _userRepository.GetAllReadOnlyAsync(cancellationToken);
    }
}

public class GetAllFamiliesQueryHandler : IQueryHandler<GetAllFamiliesQuery, List<Family>>
{
    private readonly IRepository<Family> _familyRepository;

    public GetAllFamiliesQueryHandler(IRepository<Family> familyRepository)
    {
        _familyRepository = familyRepository;
    }

    public async Task<List<Family>> HandleAsync(GetAllFamiliesQuery query, CancellationToken cancellationToken = default)
    {
        return await _familyRepository.GetAllReadOnlyAsync(cancellationToken);
    }
}

public class GetAllProfilesQueryHandler : IQueryHandler<GetAllProfilesQuery, List<UserProfile>>
{
    private readonly IRepository<UserProfile> _profileRepository;
    private readonly IUserContext _userContext;

    public GetAllProfilesQueryHandler(IRepository<UserProfile> profileRepository, IUserContext userContext)
    {
        _profileRepository = profileRepository;
        _userContext = userContext;
    }

    public async Task<List<UserProfile>> HandleAsync(GetAllProfilesQuery query, CancellationToken cancellationToken = default)
    {
        var ownerId = _userContext.FamilyId ?? _userContext.UserId;
        return await _profileRepository.FindReadOnlyAsync(p => p.OwnerId == null || p.OwnerId == ownerId, cancellationToken);
    }
}

public class GetProfileByIdQueryHandler : IQueryHandler<GetProfileByIdQuery, UserProfile?>
{
    private readonly IRepository<UserProfile> _profileRepository;

    public GetProfileByIdQueryHandler(IRepository<UserProfile> profileRepository)
    {
        _profileRepository = profileRepository;
    }

    public async Task<UserProfile?> HandleAsync(GetProfileByIdQuery query, CancellationToken cancellationToken = default)
    {
        return await _profileRepository.GetByIdAsync(query.Id, cancellationToken);
    }
}

/// <summary>
/// Regra única de propriedade de perfil (R17-S1): um perfil pertence ao chamador se for
/// legado (<c>OwnerId == null</c>) ou do mesmo dono (<c>FamilyId ?? UserId</c>). Espelha o
/// escopo de <see cref="GetAllProfilesQuery"/> e é reusada por query e commands, mantendo a
/// autorização no domínio (fora do controller).
/// </summary>
public static class ProfileOwnership
{
    public static bool IsOwnedBy(UserProfile profile, IUserContext userContext)
        => profile.OwnerId == null || profile.OwnerId == (userContext.FamilyId ?? userContext.UserId);
}

public class GetOwnedProfileByIdQueryHandler : IQueryHandler<GetOwnedProfileByIdQuery, UserProfile?>
{
    private readonly IRepository<UserProfile> _profileRepository;
    private readonly IUserContext _userContext;

    public GetOwnedProfileByIdQueryHandler(IRepository<UserProfile> profileRepository, IUserContext userContext)
    {
        _profileRepository = profileRepository;
        _userContext = userContext;
    }

    public async Task<UserProfile?> HandleAsync(GetOwnedProfileByIdQuery query, CancellationToken cancellationToken = default)
    {
        var profile = await _profileRepository.GetByIdAsync(query.Id, cancellationToken);
        // Perfil de outra família → null (tratado como inexistente: evita IDOR e enumeração).
        return profile != null && ProfileOwnership.IsOwnedBy(profile, _userContext) ? profile : null;
    }
}

public class ExportUserDataQueryHandler : IQueryHandler<ExportUserDataQuery, object>
{
    private readonly IRepository<User> _userRepository;
    private readonly IRepository<Recipe> _recipeRepository;
    private readonly IRepository<PantryItem> _pantryRepository;
    private readonly IRepository<ShoppingItem> _shoppingRepository;
    private readonly IRepository<DietLog> _dietLogRepository;
    private readonly IRepository<Models.MealPlan> _mealPlanRepository;
    private readonly IRepository<WorkoutSplit> _workoutSplitRepository;
    private readonly IRepository<PurchaseRecord> _purchaseRecordRepository;
    private readonly IRepository<PurchaseHistory> _purchaseHistoryRepository;

    public ExportUserDataQueryHandler(
        IRepository<User> userRepository,
        IRepository<Recipe> recipeRepository,
        IRepository<PantryItem> pantryRepository,
        IRepository<ShoppingItem> shoppingRepository,
        IRepository<DietLog> dietLogRepository,
        IRepository<Models.MealPlan> mealPlanRepository,
        IRepository<WorkoutSplit> workoutSplitRepository,
        IRepository<PurchaseRecord> purchaseRecordRepository,
        IRepository<PurchaseHistory> purchaseHistoryRepository)
    {
        _userRepository = userRepository;
        _recipeRepository = recipeRepository;
        _pantryRepository = pantryRepository;
        _shoppingRepository = shoppingRepository;
        _dietLogRepository = dietLogRepository;
        _mealPlanRepository = mealPlanRepository;
        _workoutSplitRepository = workoutSplitRepository;
        _purchaseRecordRepository = purchaseRecordRepository;
        _purchaseHistoryRepository = purchaseHistoryRepository;
    }

    public async Task<object> HandleAsync(ExportUserDataQuery query, CancellationToken cancellationToken = default)
    {
        var user = await _userRepository.GetByIdAsync(query.UserId, cancellationToken);
        if (user == null)
        {
            throw new Exceptions.NotFoundException("error.userNotFound");
        }

        var recipes = await _recipeRepository.FindReadOnlyAsync(r => r.ProfileId == query.UserId, cancellationToken);
        var pantryItems = await _pantryRepository.FindReadOnlyAsync(p => p.ProfileId == query.UserId, cancellationToken);
        var shoppingItems = await _shoppingRepository.FindReadOnlyAsync(s => s.ProfileId == query.UserId, cancellationToken);
        var dietLogs = await _dietLogRepository.FindReadOnlyAsync(d => d.ProfileId == query.UserId, cancellationToken);
        // Dado pessoal (escopo = UserId): plano de refeições e divisões de treino também são do titular.
        var mealPlans = await _mealPlanRepository.FindReadOnlyAsync(m => m.ProfileId == query.UserId, cancellationToken);
        var workoutSplits = await _workoutSplitRepository.FindReadOnlyAsync(w => w.ProfileId == query.UserId, cancellationToken);
        // Portabilidade (LGPD) cobre também o histórico de compras — antes ficava de fora.
        var purchaseRecords = await _purchaseRecordRepository.FindReadOnlyAsync(r => r.ProfileId == query.UserId, cancellationToken);
        var purchaseHistory = await _purchaseHistoryRepository.FindReadOnlyAsync(h => h.ProfileId == query.UserId, cancellationToken);

        return new
        {
            User = new
            {
                user.Id,
                user.Email,
                user.Name,
                user.Role,
                user.FamilyId,
                user.CreatedAt
            },
            Recipes = recipes,
            PantryItems = pantryItems,
            ShoppingItems = shoppingItems,
            DietLogs = dietLogs,
            MealPlans = mealPlans,
            WorkoutSplits = workoutSplits,
            PurchaseRecords = purchaseRecords,
            PurchaseHistory = purchaseHistory
        };
    }
}
