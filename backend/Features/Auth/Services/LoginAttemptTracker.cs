using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Models;
using StackExchange.Redis;

namespace HomeSync.Api.Features.Auth.Services;

/// <summary>
/// Trava temporária por CONTA após credenciais erradas — senha ou código TOTP.
///
/// R22-S9: o rate limit é particionado por IP, então força bruta distribuída (botnet, VPN
/// rotativa) não encostava nele. Este contador é por e-mail.
///
/// R23-S3: dois níveis, para não virar arma de negação de serviço. Com um contador único por
/// e-mail, qualquer pessoa trancava a conta de um e-mail conhecido com 8 senhas erradas. Agora:
/// <list type="bullet">
///   <item><b>(e-mail, IP)</b> — limite baixo. Trava só aquele IP; a vítima, de outro lugar,
///         continua entrando.</item>
///   <item><b>e-mail, qualquer IP</b> — limite alto. Só um ataque distribuído de verdade chega
///         lá; é o preço residual e aceitável contra quem controla dezenas de IPs.</item>
/// </list>
/// </summary>
public interface ILoginAttemptTracker
{
    Task<bool> IsLockedOutAsync(string email, string? clientIp, CancellationToken cancellationToken = default);
    Task RegisterFailureAsync(string email, string? clientIp, CancellationToken cancellationToken = default);
    Task ResetAsync(string email, string? clientIp, CancellationToken cancellationToken = default);
}

/// <summary>Parâmetros e chaves compartilhados pelas implementações.</summary>
public static class LoginAttemptPolicy
{
    /// <summary>Falhas toleradas vindas do MESMO IP antes de travar aquele IP.</summary>
    public const int MaxAttemptsPerClient = 8;

    /// <summary>Falhas toleradas somando TODOS os IPs antes de travar a conta inteira.</summary>
    public const int MaxAttemptsPerAccount = 40;

    /// <summary>
    /// Janela FIXA contada a partir da primeira falha. R23-C1: a versão anterior regravava a
    /// chave a cada falha com expiração relativa ao momento da escrita — a janela deslizava, e
    /// quem insistisse mantinha a trava para sempre (o comentário dizia o contrário).
    /// </summary>
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(15);

    public static string Normalize(string email) => email.ToLowerInvariant().Trim();

    public static string AccountKey(string email) => CacheKeys.GetLoginAttemptsKey(Normalize(email));

    public static string ClientKey(string email, string? clientIp) =>
        $"{CacheKeys.GetLoginAttemptsKey(Normalize(email))}:{clientIp ?? "unknown"}";
}

/// <summary>
/// Implementação de produção. <c>INCR</c> é atômico — R23-C1: a anterior lia, somava e gravava
/// via <c>IDistributedCache</c>, que não tem incremento; falhas concorrentes se sobrescreviam e
/// o contador ficava abaixo do real, exatamente sob ataque.
/// </summary>
public class RedisLoginAttemptTracker : ILoginAttemptTracker
{
    private readonly IConnectionMultiplexer _redis;

    public RedisLoginAttemptTracker(IConnectionMultiplexer redis)
    {
        _redis = redis;
    }

    public async Task<bool> IsLockedOutAsync(string email, string? clientIp, CancellationToken cancellationToken = default)
    {
        try
        {
            var db = _redis.GetDatabase();
            var perClient = await db.StringGetAsync(LoginAttemptPolicy.ClientKey(email, clientIp));
            var perAccount = await db.StringGetAsync(LoginAttemptPolicy.AccountKey(email));
            return (int)perClient >= LoginAttemptPolicy.MaxAttemptsPerClient
                || (int)perAccount >= LoginAttemptPolicy.MaxAttemptsPerAccount;
        }
        catch (RedisException)
        {
            // Fail-open DELIBERADO: Redis fora do ar não pode trancar todo mundo fora da própria
            // conta. O rate limit por IP continua valendo como segunda camada.
            return false;
        }
    }

    public async Task RegisterFailureAsync(string email, string? clientIp, CancellationToken cancellationToken = default)
    {
        try
        {
            var db = _redis.GetDatabase();
            foreach (var key in new[] { LoginAttemptPolicy.ClientKey(email, clientIp), LoginAttemptPolicy.AccountKey(email) })
            {
                await db.StringIncrementAsync(key);
                // NX: só define a expiração se a chave ainda não tiver uma — é o que torna a
                // janela fixa a partir da 1ª falha. Idempotente: se o processo cair entre o INCR
                // e esta linha, a próxima falha define.
                await db.KeyExpireAsync(key, LoginAttemptPolicy.Window, ExpireWhen.HasNoExpiry);
            }
        }
        catch (RedisException) { /* degrada para só o rate limit por IP */ }
    }

    public async Task ResetAsync(string email, string? clientIp, CancellationToken cancellationToken = default)
    {
        try
        {
            var db = _redis.GetDatabase();
            await db.KeyDeleteAsync(new RedisKey[]
            {
                LoginAttemptPolicy.ClientKey(email, clientIp),
                LoginAttemptPolicy.AccountKey(email),
            });
        }
        catch (RedisException) { /* best-effort */ }
    }
}

/// <summary>
/// Implementação sem Redis (desenvolvimento sem Redis, testes). Por processo: com mais de uma
/// réplica cada uma contaria sozinha — por isso produção usa a de Redis.
/// </summary>
public class InMemoryLoginAttemptTracker : ILoginAttemptTracker
{
    /// <summary>A cada quantas falhas registradas a varredura de contadores vencidos roda.</summary>
    public const int SweepEvery = 256;

    private readonly ConcurrentDictionary<string, Counter> _counters = new();
    private readonly Func<DateTime> _clock;
    private long _registrations;

    /// <summary>Contadores guardados (vencidos ainda não varridos inclusive). Para testes.</summary>
    public int TrackedKeys => _counters.Count;

    public InMemoryLoginAttemptTracker() : this(() => DateTime.UtcNow) { }

    /// <summary>Relógio injetável: permite testar a expiração da janela sem esperar 15 minutos.</summary>
    public InMemoryLoginAttemptTracker(Func<DateTime> clock)
    {
        _clock = clock;
    }

    private sealed class Counter
    {
        public int Count;
        public DateTime WindowStart;
    }

    private int Read(string key)
    {
        if (!_counters.TryGetValue(key, out var counter)) return 0;
        lock (counter)
        {
            return _clock() - counter.WindowStart >= LoginAttemptPolicy.Window ? 0 : counter.Count;
        }
    }

    /// <summary>
    /// As chaves (e-mail, IP) vêm de quem ataca: sem varredura, cada combinação nova ficava no
    /// dicionário para sempre e a memória crescia sem limite.
    /// </summary>
    private void SweepExpired()
    {
        var now = _clock();
        foreach (var (key, counter) in _counters)
        {
            bool expired;
            lock (counter) { expired = now - counter.WindowStart >= LoginAttemptPolicy.Window; }
            if (expired) _counters.TryRemove(new KeyValuePair<string, Counter>(key, counter));
        }
    }

    private void Increment(string key)
    {
        var counter = _counters.GetOrAdd(key, _ => new Counter { WindowStart = _clock() });
        lock (counter)
        {
            if (_clock() - counter.WindowStart >= LoginAttemptPolicy.Window)
            {
                counter.Count = 0;
                counter.WindowStart = _clock();
            }
            counter.Count++;
        }
    }

    public Task<bool> IsLockedOutAsync(string email, string? clientIp, CancellationToken cancellationToken = default) =>
        Task.FromResult(
            Read(LoginAttemptPolicy.ClientKey(email, clientIp)) >= LoginAttemptPolicy.MaxAttemptsPerClient ||
            Read(LoginAttemptPolicy.AccountKey(email)) >= LoginAttemptPolicy.MaxAttemptsPerAccount);

    public Task RegisterFailureAsync(string email, string? clientIp, CancellationToken cancellationToken = default)
    {
        if (Interlocked.Increment(ref _registrations) % SweepEvery == 0) SweepExpired();
        Increment(LoginAttemptPolicy.ClientKey(email, clientIp));
        Increment(LoginAttemptPolicy.AccountKey(email));
        return Task.CompletedTask;
    }

    public Task ResetAsync(string email, string? clientIp, CancellationToken cancellationToken = default)
    {
        _counters.TryRemove(LoginAttemptPolicy.ClientKey(email, clientIp), out _);
        _counters.TryRemove(LoginAttemptPolicy.AccountKey(email), out _);
        return Task.CompletedTask;
    }
}
