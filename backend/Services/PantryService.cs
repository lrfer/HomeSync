using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using MongoDB.Driver;

namespace HomeSync.Api.Services;

/// <summary>
/// Serviço CRUD para itens da dispensa no MongoDB.
/// </summary>
public class PantryService : IPantryService
{
    private readonly IRepository<PantryItem> _pantryRepository;
    private readonly IUserContext _userContext;

    public PantryService(IRepository<PantryItem> pantryRepository, IUserContext userContext)
    {
        _pantryRepository = pantryRepository;
        _userContext = userContext;
    }

    public async Task<List<PantryItem>> GetAllAsync()
    {
        var profileId = _userContext.ActiveProfileId;
        var spec = new Repositories.Specifications.PantryItemsByProfileSpec(profileId);
        var items = await _pantryRepository.FindAsync(spec);
        return items.OrderBy(p => p.Name).ToList();
    }

    public async Task<PantryItem?> GetByIdAsync(string id) =>
        await _pantryRepository.GetByIdAsync(id);

    /// <summary>Retorna itens que vencem nos próximos N dias.</summary>
    public async Task<List<PantryItem>> GetExpiringAsync(int days)
    {
        var profileId = _userContext.ActiveProfileId;
        var spec = new Repositories.Specifications.PantryItemsExpiringSpec(days, profileId);
        var items = await _pantryRepository.FindAsync(spec);
        return items.OrderBy(p => p.ExpirationDate).ToList();
    }

    public async Task<PantryItem> CreateAsync(PantryItem item)
    {
        item.ProfileId = _userContext.ActiveProfileId;
        item.CreatedAt = DateTime.UtcNow;
        item.UpdatedAt = DateTime.UtcNow;
        await _pantryRepository.CreateAsync(item);
        return item;
    }

    public async Task UpdateAsync(string id, PantryItem item)
    {
        item.ProfileId = _userContext.ActiveProfileId;
        item.UpdatedAt = DateTime.UtcNow;
        await _pantryRepository.UpdateAsync(id, item);
    }

    /// <summary>Reduz a quantidade de um item da dispensa garantindo atomicidade e concorrência.</summary>
    public async Task DeductQuantityAsync(string id, double quantityUsed)
    {
        const int maxAttempts = 5;
        for (int attempt = 1; attempt <= maxAttempts; attempt++)
        {
            var item = await _pantryRepository.GetByIdAsync(id);
            if (item == null)
            {
                return;
            }

            var deduct = item.DeductQuantity(quantityUsed);
            if (deduct <= 0)
            {
                return;
            }

            var filter = Builders<PantryItem>.Filter.And(
                Builders<PantryItem>.Filter.Eq(p => p.Id, id),
                Builders<PantryItem>.Filter.Eq(p => p.Version, item.Version)
            );
            
            var update = Builders<PantryItem>.Update
                .Set(p => p.Quantity, item.Quantity)
                .Inc(p => p.Version, 1)
                .Set(p => p.UpdatedAt, item.UpdatedAt);

            var result = await _pantryRepository.Collection.UpdateOneAsync(filter, update);
            if (result.ModifiedCount > 0)
            {
                return;
            }

            // Concorrência detectada
            if (attempt == maxAttempts)
            {
                throw new Exceptions.ConflictException("Não foi possível atualizar o item da despensa devido a conflitos de concorrência.");
            }
        }
    }


    public async Task DeleteAsync(string id) =>
        await _pantryRepository.DeleteAsync(id);
}
