using HomeSync.Api.Services;
using HomeSync.Api.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Memory;
using System.Threading.Tasks;
using System;
using System.Collections.Generic;

namespace HomeSync.Api.Middleware;

public class PermissionMiddleware
{
    private readonly RequestDelegate _next;

    public PermissionMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context, HomeSync.Api.Architecture.CQRS.IMediatorBus mediator, IMemoryCache memoryCache, IUserContext userContext)
    {
        var path = context.Request.Path.Value?.ToLowerInvariant() ?? "";

        // Ignorar caminhos públicos de autenticação e documentação
        if (path.StartsWith("/swagger") ||
            path.Contains("/auth/login-basic") ||
            path.Contains("/auth/google-login"))
        {
            await _next(context);
            return;
        }

        // Buscar ID do usuário a partir dos claims da autenticação JWT ou fallbacks
        var userId = userContext.UserId;
        if (!string.IsNullOrEmpty(userId))
        {
            var cacheKey = CacheKeys.GetUserPermissionsKey(userId);

            // Tenta obter do cache em memória
            if (!memoryCache.TryGetValue(cacheKey, out (string Role, List<string> AllowedTabs) cachedPerms))
            {
                // Se não estiver no cache, busca no banco e salva no cache por 30 minutos
                var user = await mediator.QueryAsync(new HomeSync.Api.Features.Auth.GetUserByIdQuery(userId));
                if (user != null)
                {
                    cachedPerms = (user.Role, user.AllowedTabs);
                    var cacheEntryOptions = new MemoryCacheEntryOptions()
                        .SetAbsoluteExpiration(TimeSpan.FromMinutes(30));
                    memoryCache.Set(cacheKey, cachedPerms, cacheEntryOptions);
                }
                else
                {
                    // Se o usuário não existir mais no banco
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    context.Response.ContentType = "application/json";
                    await context.Response.WriteAsJsonAsync(new { message = "Usuário não encontrado ou inativo." });
                    return;
                }
            }

            // Validar X-Active-Profile-Id: garantir que o perfil pertence ao usuário atual
            var requestedProfileId = context.Request.Headers["X-Active-Profile-Id"].ToString();
            if (!string.IsNullOrEmpty(requestedProfileId) && cachedPerms.Role != Roles.SystemAdmin)
            {
                var ownerId = userContext.FamilyId ?? userId;
                var profileCacheKey = $"profile_owner_{requestedProfileId}";

                if (!memoryCache.TryGetValue(profileCacheKey, out string? cachedOwnerId))
                {
                    var profile = await mediator.QueryAsync(new HomeSync.Api.Features.Auth.GetProfileByIdQuery(requestedProfileId));
                    cachedOwnerId = profile?.OwnerId;
                    // Perfis sem OwnerId são legados; aceitar (null = legado dev/teste)
                    var opts = new MemoryCacheEntryOptions().SetAbsoluteExpiration(TimeSpan.FromMinutes(15));
                    memoryCache.Set(profileCacheKey, cachedOwnerId, opts);
                }

                if (cachedOwnerId != null && cachedOwnerId != ownerId)
                {
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    context.Response.ContentType = "application/json";
                    await context.Response.WriteAsJsonAsync(new { message = "Acesso negado: este perfil não pertence à sua conta ou família." });
                    return;
                }
            }

            // Injetar os cabeçalhos de permissão atualizados na resposta e expô-los via CORS
            context.Response.Headers.Append("Access-Control-Expose-Headers", "X-User-Allowed-Tabs, X-User-Role");
            context.Response.Headers.Append("X-User-Allowed-Tabs", string.Join(",", cachedPerms.AllowedTabs));
            context.Response.Headers.Append("X-User-Role", cachedPerms.Role);

            // SystemAdmin tem acesso irrestrito
            if (cachedPerms.Role == Roles.SystemAdmin)
            {
                await _next(context);
                return;
            }

            // Verificar acesso baseado no path da requisição
            bool isAllowed = true;

            if (path.Contains("/recipes") || path.Contains("/recipe"))
            {
                isAllowed = cachedPerms.AllowedTabs.Contains(AllowedTabs.Recipes);
            }
            else if (path.Contains("/shopping"))
            {
                isAllowed = cachedPerms.AllowedTabs.Contains(AllowedTabs.Shopping);
            }
            else if (path.Contains("/pantry"))
            {
                isAllowed = cachedPerms.AllowedTabs.Contains(AllowedTabs.Pantry);
            }
            else if (path.Contains("/diet"))
            {
                isAllowed = cachedPerms.AllowedTabs.Contains(AllowedTabs.Diet);
            }

            if (!isAllowed)
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                context.Response.ContentType = "application/json";
                await context.Response.WriteAsJsonAsync(new { message = "Acesso negado: você não tem permissão para acessar esta funcionalidade." });
                return;
            }
        }

        await _next(context);
    }
}
