using System;
using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Models;
using Microsoft.Extensions.Caching.Distributed;
using StackExchange.Redis;

namespace HomeSync.Api.Features.Auth.Services;

/// <summary>
/// Trava temporária por CONTA após senhas erradas seguidas.
///
/// R22-S9: o rate limit é particionado por IP, então a força bruta distribuída (botnet, VPN
/// rotativa) não encostava no limite — e 10 tentativas/min por IP ainda dão ~14 mil/dia contra
/// uma única conta. Este contador é por e-mail, então segue valendo independente de quantos IPs
/// o atacante use.
/// </summary>
public interface ILoginAttemptTracker
{
    Task<bool> IsLockedOutAsync(string email, CancellationToken cancellationToken = default);
    Task RegisterFailureAsync(string email, CancellationToken cancellationToken = default);
    Task ResetAsync(string email, CancellationToken cancellationToken = default);
}

public class LoginAttemptTracker : ILoginAttemptTracker
{
    /// <summary>Falhas toleradas antes da trava.</summary>
    public const int MaxAttempts = 8;

    /// <summary>Janela de contagem e duração da trava.</summary>
    public static readonly TimeSpan LockoutWindow = TimeSpan.FromMinutes(15);

    private readonly IDistributedCache _cache;

    public LoginAttemptTracker(IDistributedCache cache)
    {
        _cache = cache;
    }

    private static string Key(string email) => CacheKeys.GetLoginAttemptsKey(email.ToLowerInvariant().Trim());

    public async Task<bool> IsLockedOutAsync(string email, CancellationToken cancellationToken = default)
    {
        var count = await ReadAsync(email, cancellationToken);
        return count >= MaxAttempts;
    }

    public async Task RegisterFailureAsync(string email, CancellationToken cancellationToken = default)
    {
        var count = await ReadAsync(email, cancellationToken) + 1;
        try
        {
            // Expiração ABSOLUTA (não sliding): a janela conta a partir da primeira falha, então
            // tentar sem parar não empurra a trava para frente indefinidamente.
            await _cache.SetStringAsync(
                Key(email),
                count.ToString(),
                new DistributedCacheEntryOptions().SetAbsoluteExpiration(LockoutWindow),
                cancellationToken);
        }
        catch (RedisException) { /* cache indisponível: degrada para só o rate-limit por IP */ }
    }

    public async Task ResetAsync(string email, CancellationToken cancellationToken = default)
    {
        try { await _cache.RemoveAsync(Key(email), cancellationToken); }
        catch (RedisException) { /* best-effort */ }
    }

    private async Task<int> ReadAsync(string email, CancellationToken cancellationToken)
    {
        try
        {
            var raw = await _cache.GetStringAsync(Key(email), cancellationToken);
            return int.TryParse(raw, out var parsed) ? parsed : 0;
        }
        catch (RedisException)
        {
            // Fail-open DELIBERADO: se o Redis cair, ninguém fica trancado fora da própria conta.
            // O rate-limit por IP continua de pé como segunda camada.
            return 0;
        }
    }
}
