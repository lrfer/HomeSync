using System.Collections.Generic;
using FluentAssertions;
using HomeSync.Api.Services;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace HomeSync.Api.Tests.Architecture;

// R16-QA8: smoke da seleção de cache em AddHomeSyncServices — sem ConnectionStrings:Redis usa
// o MemoryDistributedCache (fallback in-process); com a conn string resolve o cache Redis
// (sem conectar ao resolver — a conexão é lazy). Garante que o switch de DI não regride.
public class DependencyInjectionCacheTests
{
    private static ServiceProvider BuildProvider(params (string Key, string Value)[] settings)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(settings.ToDictionaryOrEmpty())
            .Build();
        var services = new ServiceCollection();
        services.AddLogging(); // UserPermissionsCache depende de ILogger<>
        services.AddHomeSyncServices(config);
        return services.BuildServiceProvider();
    }

    [Fact]
    public void SemRedis_ResolveMemoryDistributedCache()
    {
        using var sp = BuildProvider();

        sp.GetRequiredService<IDistributedCache>().Should().BeOfType<MemoryDistributedCache>();
        sp.GetRequiredService<IUserPermissionsCache>().Should().NotBeNull();
    }

    [Fact]
    public void ComRedis_ResolveCacheRedis_SemConectar()
    {
        using var sp = BuildProvider(("ConnectionStrings:Redis", "localhost:6379"));

        // RedisCache é resolvido lazily (não conecta ao Redis ao apenas resolver o serviço).
        sp.GetRequiredService<IDistributedCache>().Should().NotBeOfType<MemoryDistributedCache>();
    }
}

internal static class DiTestExtensions
{
    public static Dictionary<string, string?> ToDictionaryOrEmpty(this (string Key, string Value)[] pairs)
    {
        var dict = new Dictionary<string, string?>();
        foreach (var (key, value) in pairs)
            dict[key] = value;
        return dict;
    }
}
