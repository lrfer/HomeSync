using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Models;

namespace HomeSync.Api.Services;

/// <summary>
/// Cache resiliente das permissões de usuário (Role/AllowedTabs/FamilyId).
/// Centraliza serialização, TTL e a política de degradação (fail-open) das
/// operações de cache distribuído, evitando que uma falha do Redis derrube
/// requests autenticadas — o chamador recai no banco quando o cache falha.
/// </summary>
public interface IUserPermissionsCache
{
    /// <summary>
    /// Tenta ler as permissões do cache. Retorna null em cache-miss, entrada
    /// corrompida (que é então invalidada) ou falha de cache (degrada para null
    /// → o chamador deve buscar no banco). Nunca lança por falha de cache.
    /// </summary>
    Task<CachedUserPermissions?> TryGetAsync(string userId, CancellationToken cancellationToken = default);

    /// <summary>Grava as permissões no cache com o TTL padrão. Best-effort: falha de cache é logada e ignorada.</summary>
    Task SetAsync(string userId, CachedUserPermissions permissions, CancellationToken cancellationToken = default);

    /// <summary>Remove a entrada do cache (lazy reload na próxima leitura). Best-effort: falha de cache é logada e ignorada.</summary>
    Task InvalidateAsync(string userId, CancellationToken cancellationToken = default);
}
