using FluentAssertions;
using HomeSync.Api.Models;
using HomeSync.Api.Services;
using HomeSync.Api.Services.Implementations;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace HomeSync.Api.Tests.Services.Implementations;

public class UserPermissionsCacheTests
{
    private readonly IDistributedCache _backing =
        new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions()));
    private readonly IUserPermissionsCache _sut;

    public UserPermissionsCacheTests()
    {
        _sut = new UserPermissionsCache(_backing, NullLogger<UserPermissionsCache>.Instance);
    }

    [Fact]
    public async Task SetAsync_DepoisTryGetAsync_FazRoundtrip()
    {
        var perms = new CachedUserPermissions(Roles.FamilyAdmin, new List<string> { "pantry", "recipes" }, "fam-1");
        await _sut.SetAsync("u-1", perms);

        var result = await _sut.TryGetAsync("u-1");

        result.Should().NotBeNull();
        result!.Role.Should().Be(Roles.FamilyAdmin);
        result.AllowedTabs.Should().BeEquivalentTo("pantry", "recipes");
        result.FamilyId.Should().Be("fam-1");
    }

    [Fact]
    public async Task TryGetAsync_SemEntrada_RetornaNull()
    {
        (await _sut.TryGetAsync("inexistente")).Should().BeNull();
    }

    [Fact]
    public async Task InvalidateAsync_RemoveAEntrada()
    {
        await _sut.SetAsync("u-1", new CachedUserPermissions(Roles.Member, new List<string>(), null));

        await _sut.InvalidateAsync("u-1");

        (await _sut.TryGetAsync("u-1")).Should().BeNull();
    }

    [Fact]
    public async Task TryGetAsync_EntradaCorrompida_RetornaNullEInvalida()
    {
        // Simula formato antigo/corrompido sobrevivendo no Redis.
        await _backing.SetStringAsync(CacheKeys.GetUserPermissionsKey("u-1"), "{ json invalido ::");

        var result = await _sut.TryGetAsync("u-1");

        result.Should().BeNull();
        // A entrada inválida deve ter sido removida (não fica envenenando leituras futuras).
        (await _backing.GetStringAsync(CacheKeys.GetUserPermissionsKey("u-1"))).Should().BeNull();
    }
}
