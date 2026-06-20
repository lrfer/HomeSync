using System.Security.Claims;
using FluentAssertions;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Authorization;
using HomeSync.Api.Features.Auth;
using HomeSync.Api.Models;
using HomeSync.Api.Services;
using HomeSync.Api.Services.Implementations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace HomeSync.Api.Tests.Authorization;

public class TabAuthorizationHandlerTests
{
    private readonly Mock<IMediatorBus> _mediatorMock = new();

    private static IUserPermissionsCache NovaPerms() =>
        new UserPermissionsCache(
            new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions())),
            NullLogger<UserPermissionsCache>.Instance);

    private TabAuthorizationHandler CriarHandler(IUserPermissionsCache? cache = null) =>
        new(_mediatorMock.Object, cache ?? NovaPerms());

    private static AuthorizationHandlerContext CriarContexto(string tab, params Claim[] claims)
    {
        var requirements = new[] { new TabRequirement(tab) };
        var identity = new ClaimsIdentity(claims, "Test");
        var user = new ClaimsPrincipal(identity);
        return new AuthorizationHandlerContext(requirements, user, null);
    }

    // ──── Sem userId ────

    [Fact]
    public async Task HandleRequirement_SemUserId_NaoSucceed()
    {
        var handler = CriarHandler();
        var ctx = CriarContexto("pantry"); // nenhum claim

        await handler.HandleAsync(ctx);

        ctx.HasSucceeded.Should().BeFalse();
        _mediatorMock.VerifyNoOtherCalls();
    }

    // ──── SystemAdmin ────

    [Fact]
    public async Task HandleRequirement_SystemAdmin_SucceedSemConsultarMediator()
    {
        var handler = CriarHandler();
        var ctx = CriarContexto("pantry",
            new Claim(ClaimTypes.NameIdentifier, "admin-1"),
            new Claim(ClaimTypes.Role, Roles.SystemAdmin));

        await handler.HandleAsync(ctx);

        ctx.HasSucceeded.Should().BeTrue();
        _mediatorMock.VerifyNoOtherCalls();
    }

    // ──── Tab permitida / negada ────

    [Fact]
    public async Task HandleRequirement_TabNaLista_Succeed()
    {
        var handler = CriarHandler();
        var ctx = CriarContexto("pantry",
            new Claim(ClaimTypes.NameIdentifier, "user-1"),
            new Claim(ClaimTypes.Role, Roles.Member));
        _mediatorMock
            .Setup(m => m.QueryAsync(It.IsAny<GetUserByIdQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new User { Id = "user-1", Role = Roles.Member, AllowedTabs = ["pantry", "recipes"] });

        await handler.HandleAsync(ctx);

        ctx.HasSucceeded.Should().BeTrue();
    }

    [Fact]
    public async Task HandleRequirement_TabForaDaLista_NaoSucceed()
    {
        var handler = CriarHandler();
        var ctx = CriarContexto("diet",
            new Claim(ClaimTypes.NameIdentifier, "user-1"),
            new Claim(ClaimTypes.Role, Roles.Member));
        _mediatorMock
            .Setup(m => m.QueryAsync(It.IsAny<GetUserByIdQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new User { Id = "user-1", Role = Roles.Member, AllowedTabs = ["pantry", "recipes"] });

        await handler.HandleAsync(ctx);

        ctx.HasSucceeded.Should().BeFalse();
    }

    [Fact]
    public async Task HandleRequirement_UsuarioNaoEncontrado_NaoSucceed()
    {
        var handler = CriarHandler();
        var ctx = CriarContexto("pantry",
            new Claim(ClaimTypes.NameIdentifier, "user-inexistente"),
            new Claim(ClaimTypes.Role, Roles.Member));
        _mediatorMock
            .Setup(m => m.QueryAsync(It.IsAny<GetUserByIdQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((User?)null);

        await handler.HandleAsync(ctx);

        ctx.HasSucceeded.Should().BeFalse();
    }

    // ──── Cache ────

    [Fact]
    public async Task HandleRequirement_CacheHit_NaoChamaMediator()
    {
        var perms = NovaPerms();
        await perms.SetAsync("user-1", new CachedUserPermissions(Roles.Member, new List<string> { "pantry" }, "fam-1"));

        var handler = CriarHandler(perms);
        var ctx = CriarContexto("pantry",
            new Claim(ClaimTypes.NameIdentifier, "user-1"),
            new Claim(ClaimTypes.Role, Roles.Member));

        await handler.HandleAsync(ctx);

        ctx.HasSucceeded.Should().BeTrue();
        _mediatorMock.Verify(
            m => m.QueryAsync(It.IsAny<GetUserByIdQuery>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }
}
