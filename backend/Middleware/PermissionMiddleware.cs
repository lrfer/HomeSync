using HomeSync.Api.Services;
using HomeSync.Api.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Distributed;
using System.Threading.Tasks;
using System;
using System.Collections.Generic;
using StackExchange.Redis;

namespace HomeSync.Api.Middleware;

public class PermissionMiddleware
{
    private readonly RequestDelegate _next;

    public PermissionMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context, HomeSync.Api.Architecture.CQRS.IMediatorBus mediator, IDistributedCache distributedCache, IUserPermissionsCache permissionsCache, IUserContext userContext)
    {
        var path = context.Request.Path.Value?.ToLowerInvariant() ?? "";

        // Ignorar caminhos públicos de autenticação e documentação
        if (path.StartsWith("/swagger") ||
            path.Contains("/auth/google-login"))
        {
            await _next(context);
            return;
        }

        // Buscar ID do usuário a partir dos claims da autenticação JWT ou fallbacks
        var userId = userContext.UserId;
        if (!string.IsNullOrEmpty(userId))
        {
            // Cache resiliente (fail-open): se o Redis cair, TryGet devolve null e caímos no banco.
            var cachedPerms = await permissionsCache.TryGetAsync(userId);

            if (cachedPerms == null)
            {
                // Se não estiver no cache, busca no banco e repovoa o cache
                var user = await mediator.QueryAsync(new HomeSync.Api.Features.Auth.GetUserByIdQuery(userId));
                if (user != null)
                {
                    cachedPerms = new CachedUserPermissions(user.Role, user.AllowedTabs, user.FamilyId);
                    await permissionsCache.SetAsync(userId, cachedPerms);
                }
                else
                {
                    // Se o usuário não existir mais no banco
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    context.Response.ContentType = "application/json";
                    await context.Response.WriteAsJsonAsync(new { message = "error.userNotFoundOrInactive" });
                    return;
                }
            }

            // Validar X-Active-Profile-Id: garantir que o perfil pertence ao usuário atual
            var requestedProfileId = context.Request.Headers["X-Active-Profile-Id"].ToString();
            if (!string.IsNullOrEmpty(requestedProfileId) && cachedPerms.Role != Roles.SystemAdmin)
            {
                var ownerId = userContext.FamilyId ?? userId;
                var profileCacheKey = CacheKeys.GetProfileOwnerKey(requestedProfileId);

                string? cachedOwnerId = null;
                try { cachedOwnerId = await distributedCache.GetStringAsync(profileCacheKey); }
                catch (RedisException) { /* fail-open: segue para o banco */ }

                if (string.IsNullOrEmpty(cachedOwnerId))
                {
                    var profile = await mediator.QueryAsync(new HomeSync.Api.Features.Auth.GetProfileByIdQuery(requestedProfileId));
                    cachedOwnerId = profile?.OwnerId;
                    // Perfis sem OwnerId são legados; aceitar (null = legado dev/teste)
                    if (cachedOwnerId != null)
                    {
                        var opts = new DistributedCacheEntryOptions().SetAbsoluteExpiration(TimeSpan.FromMinutes(15));
                        try { await distributedCache.SetStringAsync(profileCacheKey, cachedOwnerId, opts); }
                        catch (RedisException) { /* best-effort */ }
                    }
                }

                if (cachedOwnerId != null && cachedOwnerId != ownerId)
                {
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    context.Response.ContentType = "application/json";
                    await context.Response.WriteAsJsonAsync(new { message = "error.accessDeniedProfileNotBelong" });
                    return;
                }
            }

            // Injetar os cabeçalhos de permissão atualizados na resposta e expô-los via CORS.
            // R22-B9: era Append, que ACRESCENTA um segundo Access-Control-Expose-Headers ao que
            // o CORS já emitiu (WithExposedHeaders("ETag")) — header duplicado na resposta.
            // Atribuição direta nos três: são valores únicos, não listas acumuláveis.
            context.Response.Headers["Access-Control-Expose-Headers"] = "ETag, X-User-Allowed-Tabs, X-User-Role";
            context.Response.Headers["X-User-Allowed-Tabs"] = string.Join(",", cachedPerms.AllowedTabs);
            context.Response.Headers["X-User-Role"] = cachedPerms.Role;

            // Armazenar no HttpContext.Items para evitar novas buscas no cache na mesma request
            context.Items["UserPermissions"] = cachedPerms;

            // Verificação de permissão de aba delegada a políticas ASP.NET por controller ([Authorize(Policy = "RequiresX")])
        }

        await _next(context);
    }
}
