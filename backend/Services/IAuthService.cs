using System.Collections.Generic;
using System.Threading.Tasks;
using HomeSync.Api.Models;
using HomeSync.Api.DTOs.Requests;

namespace HomeSync.Api.Services;

public interface IAuthService
{
    Task<User?> GetUserByIdAsync(string id);
    Task<User?> GetUserByEmailAsync(string email);
    Task<User> CreateUserAsync(User user);
    Task UpdateUserAsync(string id, User user);
    Task<List<User>> GetFamilyMembersAsync(string familyId);
    Task<Family?> GetFamilyByIdAsync(string id);
    Task<Family?> GetFamilyByCodeAsync(string code);
    Task<Family> CreateFamilyAsync(string name, string creatorUserId);
    Task<bool> JoinFamilyAsync(string userId, string code);
    Task<List<User>> GetAllUsersAsync();
    Task<List<Family>> GetAllFamiliesAsync();
    Task DeleteUserAsync(string id);
    Task<User?> AuthenticateAsync(string email, string password);
    Task UpdateMemberRoleAsync(string requestingUserId, string targetUserId, UpdateMemberRequest request);
}
