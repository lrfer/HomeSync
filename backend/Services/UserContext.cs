using System.Security.Claims;
using Microsoft.AspNetCore.Http;

namespace HomeSync.Api.Services;

public class UserContext : IUserContext
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public UserContext(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    private ClaimsPrincipal? User => _httpContextAccessor.HttpContext?.User;

    public string? UserId => User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
    
    public string? FamilyId => User?.FindFirst("FamilyId")?.Value;

    public string? UserName => User?.FindFirst(ClaimTypes.Name)?.Value;

    public string? UserEmail => User?.FindFirst(ClaimTypes.Email)?.Value;

    public string? Role => User?.FindFirst(ClaimTypes.Role)?.Value;

    public string ActiveProfileId
    {
        get
        {
            var httpContext = _httpContextAccessor.HttpContext;
            if (httpContext != null)
            {
                var overrideProfileId = httpContext.Request.Headers["X-Active-Profile-Id"].ToString()
                    ?? httpContext.Request.Query["profileId"].ToString();

                if (!string.IsNullOrEmpty(overrideProfileId))
                {
                    return overrideProfileId;
                }
            }

            var famId = FamilyId;
            if (!string.IsNullOrEmpty(famId))
            {
                return famId;
            }
            return UserId ?? string.Empty;
        }
    }
}
