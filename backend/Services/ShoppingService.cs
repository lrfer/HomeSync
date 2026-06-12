using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using MongoDB.Driver;

namespace HomeSync.Api.Services;

public class ShoppingService : IShoppingService
{
    private readonly IRepository<ShoppingItem> _shoppingItemRepository;
    private readonly IRepository<PantryItem> _pantryItemRepository;
    private readonly IUserContext _userContext;

    public ShoppingService(IRepository<ShoppingItem> shoppingItemRepository, IRepository<PantryItem> pantryItemRepository, IUserContext userContext)
    {
        _shoppingItemRepository = shoppingItemRepository;
        _pantryItemRepository = pantryItemRepository;
        _userContext = userContext;
    }

    public async Task<List<ShoppingItem>> GetAllAsync()
    {
        var profileId = _userContext.ActiveProfileId;
        var filter = !string.IsNullOrEmpty(profileId)
            ? Builders<ShoppingItem>.Filter.Eq(s => s.ProfileId, profileId)
            : Builders<ShoppingItem>.Filter.Empty;
        var items = await _shoppingItemRepository.FindAsync(filter);
        return items.OrderBy(s => s.IsChecked).ThenByDescending(s => s.CreatedAt).ToList();
    }

    public async Task<ShoppingItem?> GetByIdAsync(string id) =>
        await _shoppingItemRepository.GetByIdAsync(id);

    public async Task<ShoppingItem> CreateAsync(ShoppingItem item)
    {
        item.ProfileId = _userContext.ActiveProfileId;
        item.CreatedAt = DateTime.UtcNow;
        await _shoppingItemRepository.CreateAsync(item);
        return item;
    }

    public async Task CreateBatchAsync(List<ShoppingItem> items)
    {
        if (items == null || items.Count == 0) return;
        var profileId = _userContext.ActiveProfileId;
        foreach (var item in items)
        {
            item.ProfileId = profileId;
            item.CreatedAt = DateTime.UtcNow;
        }
        await _shoppingItemRepository.CreateBatchAsync(items);
    }

    public async Task UpdateAsync(string id, ShoppingItem item)
    {
        item.ProfileId = _userContext.ActiveProfileId;
        var existing = await _shoppingItemRepository.GetByIdAsync(id);
        if (existing != null)
        {
            if (existing.IsChecked != item.IsChecked)
            {
                existing.ToggleChecked(item.IsChecked);
                item.IsChecked = existing.IsChecked;
                item.CheckedAt = existing.CheckedAt;
            }
        }
        await _shoppingItemRepository.UpdateAsync(id, item);
    }

    public async Task DeleteAsync(string id) =>
        await _shoppingItemRepository.DeleteAsync(id);

    public async Task<double?> GetLastPriceAsync(string name)
    {
        var profileId = _userContext.ActiveProfileId;
        var cleanName = name.ToLowerInvariant().Trim();
        var regexPattern = $"^{System.Text.RegularExpressions.Regex.Escape(cleanName)}$";

        // 1. Procura na lista de compras (itens comprados/marcados) usando busca case-insensitive
        var shoppingFilter = Builders<ShoppingItem>.Filter.Regex(s => s.Name, new MongoDB.Bson.BsonRegularExpression(regexPattern, "i")) &
                             Builders<ShoppingItem>.Filter.Ne(s => s.Price, null) &
                             Builders<ShoppingItem>.Filter.Eq(s => s.IsChecked, true);
        if (!string.IsNullOrEmpty(profileId))
            shoppingFilter &= Builders<ShoppingItem>.Filter.Eq(s => s.ProfileId, profileId);

        var shoppingItems = await _shoppingItemRepository.FindAsync(shoppingFilter);
        var lastShopping = shoppingItems.OrderByDescending(s => s.CheckedAt).FirstOrDefault();

        if (lastShopping != null) return lastShopping.Price;

        // 2. Procura na dispensa usando busca case-insensitive
        var pantryFilter = Builders<PantryItem>.Filter.Regex(p => p.Name, new MongoDB.Bson.BsonRegularExpression(regexPattern, "i")) &
                           Builders<PantryItem>.Filter.Ne(p => p.Price, null);
        if (!string.IsNullOrEmpty(profileId))
            pantryFilter &= Builders<PantryItem>.Filter.Eq(p => p.ProfileId, profileId);

        var pantryItems = await _pantryItemRepository.FindAsync(pantryFilter);
        var lastPantry = pantryItems.OrderByDescending(p => p.UpdatedAt).FirstOrDefault();

        return lastPantry?.Price;
    }

    public async Task<(double TotalSpent, List<ShoppingItem> Items)> GetExpensesAsync(DateTime from, DateTime to)
    {
        var profileId = _userContext.ActiveProfileId;
        var start = from.Date;
        var end = to.Date.AddDays(1).AddTicks(-1);

        var dateFilter = Builders<ShoppingItem>.Filter.Gte(s => s.CheckedAt, start) &
                          Builders<ShoppingItem>.Filter.Lte(s => s.CheckedAt, end) &
                          Builders<ShoppingItem>.Filter.Eq(s => s.IsChecked, true);

        if (!string.IsNullOrEmpty(profileId))
            dateFilter &= Builders<ShoppingItem>.Filter.Eq(s => s.ProfileId, profileId);

        var items = await _shoppingItemRepository.FindAsync(dateFilter);
        var sortedItems = items.OrderByDescending(s => s.CheckedAt).ToList();

        var total = sortedItems.Sum(i => (i.Price ?? 0) * i.Quantity);

        return (total, sortedItems);
    }

    public async Task ClearCompletedAsync()
    {
        var profileId = _userContext.ActiveProfileId;
        var filter = Builders<ShoppingItem>.Filter.Eq(s => s.IsChecked, true);
        if (!string.IsNullOrEmpty(profileId))
            filter &= Builders<ShoppingItem>.Filter.Eq(s => s.ProfileId, profileId);

        await _shoppingItemRepository.DeleteManyAsync(filter);
    }
}
