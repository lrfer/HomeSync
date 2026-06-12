using HomeSync.Api.Models;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace HomeSync.Api.Services;

public interface IProfileService
{
    Task<List<UserProfile>> GetAllAsync();
    Task<UserProfile?> GetByIdAsync(string id);
    Task<UserProfile> CreateAsync(UserProfile profile);
    Task UpdateAsync(string id, UserProfile profile);
    Task DeleteAsync(string id);
}
