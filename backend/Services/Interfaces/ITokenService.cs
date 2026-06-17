using HomeSync.Api.Models;

namespace HomeSync.Api.Services;

public interface ITokenService
{
    string GenerateToken(User user);
    string GenerateRefreshToken();
}
