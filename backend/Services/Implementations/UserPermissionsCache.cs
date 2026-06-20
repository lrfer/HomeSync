using System;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Models;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace HomeSync.Api.Services.Implementations;

/// <inheritdoc cref="IUserPermissionsCache"/>
public class UserPermissionsCache : IUserPermissionsCache
{
    // TTL único para o cache de permissões — fonte da verdade do prazo de revalidação.
    public static readonly TimeSpan Ttl = TimeSpan.FromMinutes(30);

    private readonly IDistributedCache _cache;
    private readonly ILogger<UserPermissionsCache> _logger;

    public UserPermissionsCache(IDistributedCache cache, ILogger<UserPermissionsCache> logger)
    {
        _cache = cache;
        _logger = logger;
    }

    public async Task<CachedUserPermissions?> TryGetAsync(string userId, CancellationToken cancellationToken = default)
    {
        var key = CacheKeys.GetUserPermissionsKey(userId);
        string? data;
        try
        {
            data = await _cache.GetStringAsync(key, cancellationToken);
        }
        catch (RedisException ex)
        {
            // Fail-open: Redis indisponível não pode derrubar a request. O chamador busca no banco.
            _logger.LogWarning(ex, "Falha ao ler permissões do cache (degradando para o banco). userId={UserId}", userId);
            return null;
        }

        if (string.IsNullOrEmpty(data))
            return null;

        try
        {
            return JsonSerializer.Deserialize<CachedUserPermissions>(data);
        }
        catch (JsonException ex)
        {
            // Entrada corrompida/formato antigo: invalida e trata como miss.
            _logger.LogWarning(ex, "Entrada de cache de permissões corrompida — invalidando. userId={UserId}", userId);
            await InvalidateAsync(userId, cancellationToken);
            return null;
        }
    }

    public async Task SetAsync(string userId, CachedUserPermissions permissions, CancellationToken cancellationToken = default)
    {
        var key = CacheKeys.GetUserPermissionsKey(userId);
        var options = new DistributedCacheEntryOptions().SetAbsoluteExpiration(Ttl);
        try
        {
            await _cache.SetStringAsync(key, JsonSerializer.Serialize(permissions), options, cancellationToken);
        }
        catch (RedisException ex)
        {
            _logger.LogWarning(ex, "Falha ao gravar permissões no cache (ignorado). userId={UserId}", userId);
        }
    }

    public async Task InvalidateAsync(string userId, CancellationToken cancellationToken = default)
    {
        var key = CacheKeys.GetUserPermissionsKey(userId);
        try
        {
            await _cache.RemoveAsync(key, cancellationToken);
        }
        catch (RedisException ex)
        {
            _logger.LogWarning(ex, "Falha ao invalidar permissões no cache (ignorado). userId={UserId}", userId);
        }
    }
}
