using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;

namespace HomeSync.Api.Features.Pantry;

// --- Queries ---

public record GetPantryItemsQuery : IQuery<List<PantryItem>>;

public record GetPantryItemByIdQuery(string Id) : IQuery<PantryItem?>;

public record GetExpiringPantryItemsQuery(int Days) : IQuery<List<PantryItem>>;

// --- Handlers ---

public class GetPantryItemsQueryHandler : IQueryHandler<GetPantryItemsQuery, List<PantryItem>>
{
    private readonly IRepository<PantryItem> _pantryRepository;
    private readonly IUserContext _userContext;

    public GetPantryItemsQueryHandler(IRepository<PantryItem> pantryRepository, IUserContext userContext)
    {
        _pantryRepository = pantryRepository;
        _userContext = userContext;
    }

    public async Task<List<PantryItem>> HandleAsync(GetPantryItemsQuery query, CancellationToken cancellationToken = default)
    {
        var profileId = _userContext.ActiveProfileId;
        var spec = new Repositories.Specifications.PantryItemsByProfileSpec(profileId);
        var items = await _pantryRepository.FindAsync(spec);
        return items.OrderBy(p => p.Name).ToList();
    }
}

public class GetPantryItemByIdQueryHandler : IQueryHandler<GetPantryItemByIdQuery, PantryItem?>
{
    private readonly IRepository<PantryItem> _pantryRepository;
    private readonly IUserContext _userContext;

    public GetPantryItemByIdQueryHandler(IRepository<PantryItem> pantryRepository, IUserContext userContext)
    {
        _pantryRepository = pantryRepository;
        _userContext = userContext;
    }

    public async Task<PantryItem?> HandleAsync(GetPantryItemByIdQuery query, CancellationToken cancellationToken = default)
    {
        var item = await _pantryRepository.GetByIdAsync(query.Id);
        if (item == null) return null;

        var profileId = _userContext.ActiveProfileId;
        if (!string.IsNullOrEmpty(profileId) && item.ProfileId != profileId)
        {
            throw new Exceptions.ForbiddenException("Acesso negado: este item não pertence ao seu perfil.");
        }

        return item;
    }
}

public class GetExpiringPantryItemsQueryHandler : IQueryHandler<GetExpiringPantryItemsQuery, List<PantryItem>>
{
    private readonly IRepository<PantryItem> _pantryRepository;
    private readonly IUserContext _userContext;

    public GetExpiringPantryItemsQueryHandler(IRepository<PantryItem> pantryRepository, IUserContext userContext)
    {
        _pantryRepository = pantryRepository;
        _userContext = userContext;
    }

    public async Task<List<PantryItem>> HandleAsync(GetExpiringPantryItemsQuery query, CancellationToken cancellationToken = default)
    {
        var profileId = _userContext.ActiveProfileId;
        var spec = new Repositories.Specifications.PantryItemsExpiringSpec(query.Days, profileId);
        var items = await _pantryRepository.FindAsync(spec);
        return items.OrderBy(p => p.ExpirationDate).ToList();
    }
}
