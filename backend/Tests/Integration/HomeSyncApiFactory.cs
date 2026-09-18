using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace HomeSync.Api.Tests.Integration;

/// <summary>
/// A API INTEIRA em memória (pipeline HTTP real: autenticação JWT, PermissionMiddleware, rate
/// limit, SignalR, hosted services) sobre o Postgres do Testcontainers.
///
/// Usa um banco PRÓPRIO no mesmo container: o <see cref="IntegrationTestFixture"/> cria o dele com
/// <c>EnsureCreated</c> (sem histórico de migrations), e a API sobe rodando <c>MigrateAsync</c> —
/// os dois não convivem no mesmo banco. Efeito colateral útil: todo boot prova que as migrations
/// aplicam limpas num Postgres real.
/// </summary>
public sealed class HomeSyncApiFactory : WebApplicationFactory<Program>
{
    private const string DatabaseName = "homesync_api_e2e";
    private readonly string _connectionString;

    public HomeSyncApiFactory(IntegrationTestFixture fixture)
    {
        _connectionString = new NpgsqlConnectionStringBuilder(fixture.ConnectionString) { Database = DatabaseName }.ToString();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:DefaultConnection", _connectionString);
        // Sem Redis: SignalR, cache e lockout em memória — o correto para uma instância só.
        builder.UseSetting("ConnectionStrings:Redis", string.Empty);
        builder.UseSetting("Jwt:Secret", "chave-de-teste-e2e-com-mais-de-32-caracteres!");
        // Um appsettings.json local (máquina de dev) não pode semear o admin real no banco de teste.
        builder.UseSetting("AdminSeed:Email", string.Empty);
        builder.UseSetting("AdminSeed:Password", string.Empty);
    }

    /// <summary>Grava uma família com os membros dados e devolve o id dela.</summary>
    public async Task<string> CriarFamiliaAsync(params User[] membros)
    {
        var familyId = Guid.NewGuid().ToString();
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Families.Add(new Family
        {
            Id = familyId,
            Name = "Família de teste",
            FamilyCode = Guid.NewGuid().ToString("N")[..8],
            CreatorUserId = membros[0].Id!,
        });
        foreach (var membro in membros)
        {
            membro.FamilyId = familyId;
            db.Users.Add(membro);
        }
        await db.SaveChangesAsync();
        return familyId;
    }

    public static User NovoUsuario(string nome) => new()
    {
        Id = Guid.NewGuid().ToString(),
        Email = $"{nome.ToLowerInvariant()}-{Guid.NewGuid():N}@e2e.test",
        Name = nome,
        Role = Roles.Member,
    };

    public string TokenPara(User user) => Services.GetRequiredService<ITokenService>().GenerateToken(user);

    public HttpClient ClienteHttp(User user)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", TokenPara(user));
        return client;
    }

    /// <summary>
    /// Conexão SignalR de verdade contra o TestServer. Long polling porque o TestServer não expõe
    /// WebSocket pelo HttpMessageHandler — o hub, os grupos e a autorização são os mesmos.
    /// </summary>
    public HubConnection ConexaoSignalR(User user) =>
        new HubConnectionBuilder()
            .WithUrl(new Uri(Server.BaseAddress, "api/sync-hub"), options =>
            {
                options.HttpMessageHandlerFactory = _ => Server.CreateHandler();
                options.AccessTokenProvider = () => Task.FromResult<string?>(TokenPara(user));
                options.Transports = HttpTransportType.LongPolling;
            })
            .Build();
}
