using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;

namespace HomeSync.Api.Services;

public class UserContext : IUserContext
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IHostEnvironment _env;

    public UserContext(IHttpContextAccessor httpContextAccessor, IHostEnvironment env)
    {
        _httpContextAccessor = httpContextAccessor;
        _env = env;
    }

    private ClaimsPrincipal? User => _httpContextAccessor.HttpContext?.User;

    public string? UserId
    {
        get
        {
            var id = User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (!string.IsNullOrEmpty(id)) return id;

            // Permitir cabeçalhos e query string apenas em ambiente de Desenvolvimento/Teste local
            if (_env.IsDevelopment())
            {
                var httpContext = _httpContextAccessor.HttpContext;
                if (httpContext != null)
                {
                    var headerVal = httpContext.Request.Headers["X-User-Id"].ToString();
                    if (!string.IsNullOrEmpty(headerVal)) return headerVal;

                    var queryVal = httpContext.Request.Query["requestingUserId"].ToString();
                    if (!string.IsNullOrEmpty(queryVal)) return queryVal;

                    var queryVal2 = httpContext.Request.Query["userId"].ToString();
                    if (!string.IsNullOrEmpty(queryVal2)) return queryVal2;
                }
            }

            return null;
        }
    }
    
    public string? FamilyId
    {
        get
        {
            var famId = User?.FindFirst("FamilyId")?.Value;
            if (!string.IsNullOrEmpty(famId)) return famId;

            // Permitir cabeçalhos apenas em ambiente de Desenvolvimento
            if (_env.IsDevelopment())
            {
                var httpContext = _httpContextAccessor.HttpContext;
                if (httpContext != null)
                {
                    var headerVal = httpContext.Request.Headers["X-Family-Id"].ToString();
                    if (!string.IsNullOrEmpty(headerVal)) return headerVal;
                }
            }

            return null;
        }
    }

    public string? UserName => User?.FindFirst(ClaimTypes.Name)?.Value;

    public string? UserEmail => User?.FindFirst(ClaimTypes.Email)?.Value;

    public string? Role
    {
        get
        {
            var role = User?.FindFirst(ClaimTypes.Role)?.Value;
            if (!string.IsNullOrEmpty(role)) return role;

            // Permitir cabeçalhos apenas em ambiente de Desenvolvimento
            if (_env.IsDevelopment())
            {
                var httpContext = _httpContextAccessor.HttpContext;
                if (httpContext != null)
                {
                    var headerVal = httpContext.Request.Headers["X-User-Role"].ToString();
                    if (!string.IsNullOrEmpty(headerVal)) return headerVal;
                }
            }

            return null;
        }
    }

    public string ActiveProfileId
    {
        get
        {
            var httpContext = _httpContextAccessor.HttpContext;
            if (httpContext != null)
            {
                // StringValues.ToString() retorna "" (nunca null) quando ausente,
                // então o fallback precisa ser uma cascata explícita de IsNullOrEmpty.
                var requestedProfileId = httpContext.Request.Headers["X-Active-Profile-Id"].ToString();
                if (string.IsNullOrEmpty(requestedProfileId))
                {
                    requestedProfileId = httpContext.Request.Query["profileId"].ToString();
                }

                // R19-SEC: header/query é escolhido pelo CLIENTE — só é honrado se corresponder
                // a um perfil que o usuário autenticado de fato possui (seu UserId ou FamilyId).
                // Antes, qualquer usuário autenticado podia ler/escrever dados de OUTRA família
                // enviando X-Active-Profile-Id arbitrário (IDOR). Exceções: Development
                // (seed/testes locais) e SystemAdmin (acesso global por mandato — SeedController
                // em produção seta o header para o perfil sendo populado).
                if (!string.IsNullOrEmpty(requestedProfileId))
                {
                    bool allowed = _env.IsDevelopment()
                        || requestedProfileId == UserId
                        || requestedProfileId == FamilyId
                        || Role == HomeSync.Api.Models.Roles.SystemAdmin;
                    if (allowed)
                    {
                        return requestedProfileId;
                    }
                    // Valor não autorizado: ignora e cai no perfil real do usuário (fail-closed).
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

