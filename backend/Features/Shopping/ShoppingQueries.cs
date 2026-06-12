using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;

namespace HomeSync.Api.Features.Shopping;

// --- Queries ---

public record GetShoppingItemsQuery : IQuery<List<ShoppingItem>>;

public record GetShoppingItemByIdQuery(string Id) : IQuery<ShoppingItem?>;

public record GetLastShoppingItemPriceQuery(string Name) : IQuery<double?>;

public record GetShoppingExpensesQuery(DateTime From, DateTime To) : IQuery<(double TotalSpent, List<ShoppingItem> Items)>;

public record GetFamilyAuditLogsQuery(string FamilyId) : IQuery<List<FamilyAuditLog>>;

// --- Handlers ---

public class GetShoppingItemsQueryHandler : IQueryHandler<GetShoppingItemsQuery, List<ShoppingItem>>
{
    private readonly IRepository<ShoppingItem> _shoppingItemRepository;
    private readonly IUserContext _userContext;

    public GetShoppingItemsQueryHandler(IRepository<ShoppingItem> shoppingItemRepository, IUserContext userContext)
    {
        _shoppingItemRepository = shoppingItemRepository;
        _userContext = userContext;
    }

    public async Task<List<ShoppingItem>> HandleAsync(GetShoppingItemsQuery query, CancellationToken cancellationToken = default)
    {
        var profileId = _userContext.ActiveProfileId;
        var items = await _shoppingItemRepository.FindAsync(s => 
            string.IsNullOrEmpty(profileId) || s.ProfileId == profileId);
        return items.OrderBy(s => s.IsChecked).ThenByDescending(s => s.CreatedAt).ToList();
    }
}

public class GetShoppingItemByIdQueryHandler : IQueryHandler<GetShoppingItemByIdQuery, ShoppingItem?>
{
    private readonly IRepository<ShoppingItem> _shoppingItemRepository;

    public GetShoppingItemByIdQueryHandler(IRepository<ShoppingItem> shoppingItemRepository)
    {
        _shoppingItemRepository = shoppingItemRepository;
    }

    public async Task<ShoppingItem?> HandleAsync(GetShoppingItemByIdQuery query, CancellationToken cancellationToken = default)
    {
        return await _shoppingItemRepository.GetByIdAsync(query.Id);
    }
}

public class GetLastShoppingItemPriceQueryHandler : IQueryHandler<GetLastShoppingItemPriceQuery, double?>
{
    private readonly IRepository<ShoppingItem> _shoppingItemRepository;
    private readonly IRepository<PantryItem> _pantryItemRepository;
    private readonly IUserContext _userContext;

    public GetLastShoppingItemPriceQueryHandler(
        IRepository<ShoppingItem> shoppingItemRepository, 
        IRepository<PantryItem> pantryItemRepository, 
        IUserContext userContext)
    {
        _shoppingItemRepository = shoppingItemRepository;
        _pantryItemRepository = pantryItemRepository;
        _userContext = userContext;
    }

    public async Task<double?> HandleAsync(GetLastShoppingItemPriceQuery query, CancellationToken cancellationToken = default)
    {
        var profileId = _userContext.ActiveProfileId;
        var cleanName = query.Name.ToLowerInvariant().Trim();

        var shoppingItems = await _shoppingItemRepository.FindAsync(s => 
            s.Name.ToLower() == cleanName && 
            s.Price != null && 
            s.IsChecked == true && 
            (string.IsNullOrEmpty(profileId) || s.ProfileId == profileId));
        
        var lastShopping = shoppingItems.OrderByDescending(s => s.CheckedAt).FirstOrDefault();
        if (lastShopping != null) return lastShopping.Price;

        var pantryItems = await _pantryItemRepository.FindAsync(p => 
            p.Name.ToLower() == cleanName && 
            p.Price != null && 
            (string.IsNullOrEmpty(profileId) || p.ProfileId == profileId));

        var lastPantry = pantryItems.OrderByDescending(p => p.UpdatedAt).FirstOrDefault();
        return lastPantry?.Price;
    }
}

public class GetShoppingExpensesQueryHandler : IQueryHandler<GetShoppingExpensesQuery, (double TotalSpent, List<ShoppingItem> Items)>
{
    private readonly IRepository<ShoppingItem> _shoppingItemRepository;
    private readonly IUserContext _userContext;

    public GetShoppingExpensesQueryHandler(IRepository<ShoppingItem> shoppingItemRepository, IUserContext userContext)
    {
        _shoppingItemRepository = shoppingItemRepository;
        _userContext = userContext;
    }

    public async Task<(double TotalSpent, List<ShoppingItem> Items)> HandleAsync(GetShoppingExpensesQuery query, CancellationToken cancellationToken = default)
    {
        var profileId = _userContext.ActiveProfileId;
        var start = query.From.Date;
        var end = query.To.Date.AddDays(1).AddTicks(-1);

        var items = await _shoppingItemRepository.FindAsync(s => 
            s.CheckedAt >= start && 
            s.CheckedAt <= end && 
            s.IsChecked == true && 
            (string.IsNullOrEmpty(profileId) || s.ProfileId == profileId));

        var sortedItems = items.OrderByDescending(s => s.CheckedAt).ToList();
        var total = sortedItems.Sum(i => (i.Price ?? 0) * i.Quantity);

        return (total, sortedItems);
    }
}

public class GetFamilyAuditLogsQueryHandler : IQueryHandler<GetFamilyAuditLogsQuery, List<FamilyAuditLog>>
{
    private readonly IRepository<FamilyAuditLog> _auditLogRepository;

    public GetFamilyAuditLogsQueryHandler(IRepository<FamilyAuditLog> auditLogRepository)
    {
        _auditLogRepository = auditLogRepository;
    }

    public async Task<List<FamilyAuditLog>> HandleAsync(GetFamilyAuditLogsQuery query, CancellationToken cancellationToken = default)
    {
        return await _auditLogRepository.FindAsync(l => l.FamilyId == query.FamilyId);
    }
}
