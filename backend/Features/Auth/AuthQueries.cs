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
        return await _userRepository.FindAsync(u => u.FamilyId == query.FamilyId, cancellationToken);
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
        return await _userRepository.GetAllAsync(cancellationToken);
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
        return await _familyRepository.GetAllAsync(cancellationToken);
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
        return await _profileRepository.FindAsync(p => p.OwnerId == null || p.OwnerId == ownerId, cancellationToken);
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

public class ExportUserDataQueryHandler : IQueryHandler<ExportUserDataQuery, object>
{
    private readonly IRepository<User> _userRepository;
    private readonly IRepository<Recipe> _recipeRepository;
    private readonly IRepository<PantryItem> _pantryRepository;
    private readonly IRepository<ShoppingItem> _shoppingRepository;
    private readonly IRepository<DietLog> _dietLogRepository;

    public ExportUserDataQueryHandler(
        IRepository<User> userRepository,
        IRepository<Recipe> recipeRepository,
        IRepository<PantryItem> pantryRepository,
        IRepository<ShoppingItem> shoppingRepository,
        IRepository<DietLog> dietLogRepository)
    {
        _userRepository = userRepository;
        _recipeRepository = recipeRepository;
        _pantryRepository = pantryRepository;
        _shoppingRepository = shoppingRepository;
        _dietLogRepository = dietLogRepository;
    }

    public async Task<object> HandleAsync(ExportUserDataQuery query, CancellationToken cancellationToken = default)
    {
        var user = await _userRepository.GetByIdAsync(query.UserId, cancellationToken);
        if (user == null)
        {
            throw new Exceptions.NotFoundException("error.userNotFound");
        }

        var recipes = await _recipeRepository.FindAsync(r => r.ProfileId == query.UserId, cancellationToken);
        var pantryItems = await _pantryRepository.FindAsync(p => p.ProfileId == query.UserId, cancellationToken);
        var shoppingItems = await _shoppingRepository.FindAsync(s => s.ProfileId == query.UserId, cancellationToken);
        var dietLogs = await _dietLogRepository.FindAsync(d => d.ProfileId == query.UserId, cancellationToken);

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
            DietLogs = dietLogs
        };
    }
}
