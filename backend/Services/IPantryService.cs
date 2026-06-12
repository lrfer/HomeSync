using System.Collections.Generic;
using System.Threading.Tasks;
using HomeSync.Api.Models;

namespace HomeSync.Api.Services;

public interface IPantryService
{
    Task<List<PantryItem>> GetAllAsync();
    Task<PantryItem?> GetByIdAsync(string id);
    Task<List<PantryItem>> GetExpiringAsync(int days);
    Task<PantryItem> CreateAsync(PantryItem item);
    Task UpdateAsync(string id, PantryItem item);
    Task DeductQuantityAsync(string id, double quantityUsed);
    Task DeleteAsync(string id);
}
