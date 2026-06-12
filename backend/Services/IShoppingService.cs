using HomeSync.Api.Models;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace HomeSync.Api.Services;

public interface IShoppingService
{
    Task<List<ShoppingItem>> GetAllAsync();
    Task<ShoppingItem?> GetByIdAsync(string id);
    Task<ShoppingItem> CreateAsync(ShoppingItem item);
    Task CreateBatchAsync(List<ShoppingItem> items);
    Task UpdateAsync(string id, ShoppingItem item);
    Task DeleteAsync(string id);
    Task<double?> GetLastPriceAsync(string name);
    Task<(double TotalSpent, List<ShoppingItem> Items)> GetExpensesAsync(DateTime from, DateTime to);
    Task ClearCompletedAsync();
}
