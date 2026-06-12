using HomeSync.Api.Models;
using HomeSync.Api.Repositories;

namespace HomeSync.Api.Services;

/// <summary>
/// Serviço CRUD para perfis de usuários.
/// </summary>
public class ProfileService : IProfileService
{
    private readonly IRepository<UserProfile> _profileRepository;

    public ProfileService(IRepository<UserProfile> profileRepository)
    {
        _profileRepository = profileRepository;
    }

    public async Task<List<UserProfile>> GetAllAsync() =>
        await _profileRepository.GetAllAsync();

    public async Task<UserProfile?> GetByIdAsync(string id) =>
        await _profileRepository.GetByIdAsync(id);

    public async Task<UserProfile> CreateAsync(UserProfile profile)
    {
        profile.CreatedAt = DateTime.UtcNow;
        await _profileRepository.CreateAsync(profile);
        return profile;
    }

    public async Task UpdateAsync(string id, UserProfile profile) =>
        await _profileRepository.UpdateAsync(id, profile);

    public async Task DeleteAsync(string id) =>
        await _profileRepository.DeleteAsync(id);
}
