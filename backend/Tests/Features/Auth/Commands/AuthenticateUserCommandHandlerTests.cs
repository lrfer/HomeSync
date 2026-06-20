using HomeSync.Api.Features.Auth.Commands;
using FluentAssertions;
using HomeSync.Api.Features.Auth;
using HomeSync.Api.Helpers;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;
using HomeSync.Api.Services.Implementations;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace HomeSync.Api.Tests.Features.Auth.Commands;

public class AuthenticateUserCommandHandlerTests
{
    private readonly Mock<IRepository<User>> _repoMock = new();
    private readonly IDistributedCache _distributedCache =
        new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions()));
    private readonly IUserPermissionsCache _permsCache;
    private readonly AuthenticateUserCommandHandler _sut;

    public AuthenticateUserCommandHandlerTests()
    {
        _permsCache = new UserPermissionsCache(_distributedCache, NullLogger<UserPermissionsCache>.Instance);

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                { "SuperAdminEmails:0", "admin@homesync.com" }
            })
            .Build();

        _sut = new AuthenticateUserCommandHandler(_repoMock.Object, _permsCache, config);
    }

    [Fact]
    public async Task Handle_EmailNaoEncontrado_RetornaNull()
    {
        _repoMock.Setup(r => r.FindOneAsync(It.IsAny<System.Linq.Expressions.Expression<Func<User, bool>>>()))
                 .ReturnsAsync((User?)null);

        var result = await _sut.HandleAsync(new AuthenticateUserCommand("nao@existe.com", "senha"));

        result.Should().BeNull();
    }

    [Fact]
    public async Task Handle_SenhaErrada_RetornaNull()
    {
        var user = new User { Id = "u-1", Email = "joao@test.com", PasswordHash = PasswordHasher.HashPassword("senhaCorreta") };
        _repoMock.Setup(r => r.FindOneAsync(It.IsAny<System.Linq.Expressions.Expression<Func<User, bool>>>()))
                 .ReturnsAsync(user);

        var result = await _sut.HandleAsync(new AuthenticateUserCommand("joao@test.com", "senhaErrada"));

        result.Should().BeNull();
    }

    [Fact]
    public async Task Handle_CredenciaisCorretas_RetornaUsuario()
    {
        var hash = PasswordHasher.HashPassword("senha123");
        var user = new User { Id = "u-1", Email = "maria@test.com", PasswordHash = hash, Role = Roles.Member };
        _repoMock.Setup(r => r.FindOneAsync(It.IsAny<System.Linq.Expressions.Expression<Func<User, bool>>>()))
                 .ReturnsAsync(user);

        var result = await _sut.HandleAsync(new AuthenticateUserCommand("maria@test.com", "senha123"));

        result.Should().NotBeNull();
        result!.Email.Should().Be("maria@test.com");
    }

    [Fact]
    public async Task Handle_SuperAdminEmail_PromoveParaSystemAdmin()
    {
        var hash = PasswordHasher.HashPassword("admin123");
        var user = new User
        {
            Id = "u-admin",
            Email = "admin@homesync.com",
            PasswordHash = hash,
            Role = Roles.Member,
            AllowedTabs = new List<string>()
        };
        _repoMock.Setup(r => r.FindOneAsync(It.IsAny<System.Linq.Expressions.Expression<Func<User, bool>>>()))
                 .ReturnsAsync(user);
        _repoMock.Setup(r => r.UpdateAsync(It.IsAny<string>(), It.IsAny<User>(), It.IsAny<CancellationToken>()))
                 .Returns(Task.CompletedTask);

        // R13-QA2: cache antigo (Member) deve ser invalidado ao promover a SystemAdmin.
        await _permsCache.SetAsync("u-admin", new CachedUserPermissions(Roles.Member, new List<string>(), null));

        var result = await _sut.HandleAsync(new AuthenticateUserCommand("admin@homesync.com", "admin123"));

        result.Should().NotBeNull();
        result!.Role.Should().Be(Roles.SystemAdmin);
        result.AllowedTabs.Should().Contain(AllowedTabs.RemoveMember);

        // A entrada de cache deve ter sido removida (lazy reload na próxima request).
        (await _permsCache.TryGetAsync("u-admin")).Should().BeNull();
    }
}
