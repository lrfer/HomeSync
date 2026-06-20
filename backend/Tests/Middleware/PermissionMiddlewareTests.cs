using FluentAssertions;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Features.Auth;
using HomeSync.Api.Middleware;
using HomeSync.Api.Models;
using HomeSync.Api.Services;
using HomeSync.Api.Services;
using HomeSync.Api.Services.Implementations;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace HomeSync.Api.Tests.Middleware;

public class PermissionMiddlewareTests
{
    private readonly Mock<IMediatorBus> _mediatorMock = new();
    private readonly Mock<IUserContext> _userContextMock = new();

    private static IDistributedCache NovaCache() =>
        new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions()));

    private static IUserPermissionsCache NovaPerms(IDistributedCache? cache = null) =>
        new UserPermissionsCache(cache ?? NovaCache(), NullLogger<UserPermissionsCache>.Instance);

    private static PermissionMiddleware CriarMiddleware(RequestDelegate? next = null)
    {
        next ??= _ => Task.CompletedTask;
        return new PermissionMiddleware(next);
    }

    private static DefaultHttpContext CriarContexto(string path, string? profileIdHeader = null)
    {
        var ctx = new DefaultHttpContext();
        ctx.Request.Path = path;
        ctx.Response.Body = new MemoryStream();
        if (profileIdHeader != null)
            ctx.Request.Headers["X-Active-Profile-Id"] = profileIdHeader;
        return ctx;
    }

    private static User CriarUsuario(string id = "user-1", string role = Roles.Member) =>
        new() { Id = id, Role = role, AllowedTabs = ["pantry", "recipes"] };

    // ──── Bypass paths públicos ────

    [Fact]
    public async Task InvokeAsync_PathSwagger_IgnoraVerificacao()
    {
        var nextCalled = false;
        var sut = CriarMiddleware(_ => { nextCalled = true; return Task.CompletedTask; });
        var ctx = CriarContexto("/swagger/index.html");

        await sut.InvokeAsync(ctx, _mediatorMock.Object, NovaCache(), NovaPerms(), _userContextMock.Object);

        nextCalled.Should().BeTrue();
        _mediatorMock.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task InvokeAsync_PathLoginBasic_IgnoraVerificacao()
    {
        var nextCalled = false;
        var sut = CriarMiddleware(_ => { nextCalled = true; return Task.CompletedTask; });
        var ctx = CriarContexto("/api/auth/login-basic");

        await sut.InvokeAsync(ctx, _mediatorMock.Object, NovaCache(), NovaPerms(), _userContextMock.Object);

        nextCalled.Should().BeTrue();
        _mediatorMock.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task InvokeAsync_PathGoogleLogin_IgnoraVerificacao()
    {
        var nextCalled = false;
        var sut = CriarMiddleware(_ => { nextCalled = true; return Task.CompletedTask; });
        var ctx = CriarContexto("/api/auth/google-login");

        await sut.InvokeAsync(ctx, _mediatorMock.Object, NovaCache(), NovaPerms(), _userContextMock.Object);

        nextCalled.Should().BeTrue();
        _mediatorMock.VerifyNoOtherCalls();
    }

    // ──── Sem userId ────

    [Fact]
    public async Task InvokeAsync_SemUserId_ChamaNextSemConsultarMediator()
    {
        var nextCalled = false;
        var sut = CriarMiddleware(_ => { nextCalled = true; return Task.CompletedTask; });
        var ctx = CriarContexto("/api/pantry");
        _userContextMock.Setup(u => u.UserId).Returns((string?)null);

        await sut.InvokeAsync(ctx, _mediatorMock.Object, NovaCache(), NovaPerms(), _userContextMock.Object);

        nextCalled.Should().BeTrue();
        _mediatorMock.VerifyNoOtherCalls();
    }

    // ──── Cache miss — usuário não encontrado no banco ────

    [Fact]
    public async Task InvokeAsync_UsuarioNaoEncontrado_Retorna401()
    {
        var sut = CriarMiddleware();
        var ctx = CriarContexto("/api/pantry");
        _userContextMock.Setup(u => u.UserId).Returns("user-1");
        _mediatorMock
            .Setup(m => m.QueryAsync(It.IsAny<GetUserByIdQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((User?)null);

        await sut.InvokeAsync(ctx, _mediatorMock.Object, NovaCache(), NovaPerms(), _userContextMock.Object);

        ctx.Response.StatusCode.Should().Be(401);
    }

    // ──── Cache miss — usuário encontrado, sem X-Active-Profile-Id ────

    [Fact]
    public async Task InvokeAsync_UsuarioEncontrado_InjetaHeadersDePermissao()
    {
        var nextCalled = false;
        var sut = CriarMiddleware(_ => { nextCalled = true; return Task.CompletedTask; });
        var ctx = CriarContexto("/api/pantry");
        var user = CriarUsuario("user-1");
        _userContextMock.Setup(u => u.UserId).Returns("user-1");
        _mediatorMock
            .Setup(m => m.QueryAsync(It.IsAny<GetUserByIdQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);

        await sut.InvokeAsync(ctx, _mediatorMock.Object, NovaCache(), NovaPerms(), _userContextMock.Object);

        nextCalled.Should().BeTrue();
        ctx.Response.Headers["X-User-Role"].ToString().Should().Be(Roles.Member);
        ctx.Response.Headers["X-User-Allowed-Tabs"].ToString().Should().Contain("pantry");
    }

    // ──── Cache hit — não consulta mediator ────

    [Fact]
    public async Task InvokeAsync_CacheHit_NaoChamaMediatorParaUsuario()
    {
        var nextCalled = false;
        var sut = CriarMiddleware(_ => { nextCalled = true; return Task.CompletedTask; });
        var ctx = CriarContexto("/api/pantry");
        _userContextMock.Setup(u => u.UserId).Returns("user-1");

        var perms = NovaPerms();
        await perms.SetAsync("user-1", new CachedUserPermissions(Roles.Member, new List<string> { "pantry" }, "fam-1"));

        await sut.InvokeAsync(ctx, _mediatorMock.Object, NovaCache(), perms, _userContextMock.Object);

        nextCalled.Should().BeTrue();
        _mediatorMock.Verify(
            m => m.QueryAsync(It.IsAny<GetUserByIdQuery>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    // ──── Validação X-Active-Profile-Id ────

    [Fact]
    public async Task InvokeAsync_PerfilDeOutroUsuario_Retorna403()
    {
        var sut = CriarMiddleware();
        var ctx = CriarContexto("/api/pantry", profileIdHeader: "profile-alheio");
        var user = CriarUsuario("user-1");
        _userContextMock.Setup(u => u.UserId).Returns("user-1");
        _userContextMock.Setup(u => u.FamilyId).Returns((string?)null);
        _mediatorMock
            .Setup(m => m.QueryAsync(It.IsAny<GetUserByIdQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);
        _mediatorMock
            .Setup(m => m.QueryAsync(It.IsAny<GetProfileByIdQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UserProfile { Id = "profile-alheio", OwnerId = "outro-usuario" });

        await sut.InvokeAsync(ctx, _mediatorMock.Object, NovaCache(), NovaPerms(), _userContextMock.Object);

        ctx.Response.StatusCode.Should().Be(403);
    }

    [Fact]
    public async Task InvokeAsync_PerfilDoProprioUsuario_ChamaNext()
    {
        var nextCalled = false;
        var sut = CriarMiddleware(_ => { nextCalled = true; return Task.CompletedTask; });
        var ctx = CriarContexto("/api/pantry", profileIdHeader: "profile-meu");
        var user = CriarUsuario("user-1");
        _userContextMock.Setup(u => u.UserId).Returns("user-1");
        _userContextMock.Setup(u => u.FamilyId).Returns((string?)null);
        _mediatorMock
            .Setup(m => m.QueryAsync(It.IsAny<GetUserByIdQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);
        _mediatorMock
            .Setup(m => m.QueryAsync(It.IsAny<GetProfileByIdQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UserProfile { Id = "profile-meu", OwnerId = "user-1" });

        await sut.InvokeAsync(ctx, _mediatorMock.Object, NovaCache(), NovaPerms(), _userContextMock.Object);

        nextCalled.Should().BeTrue();
    }

    [Fact]
    public async Task InvokeAsync_PerfilDaFamilia_UsaFamilyIdComoOwner()
    {
        var nextCalled = false;
        var sut = CriarMiddleware(_ => { nextCalled = true; return Task.CompletedTask; });
        var ctx = CriarContexto("/api/pantry", profileIdHeader: "profile-familia");
        var user = CriarUsuario("user-1");
        _userContextMock.Setup(u => u.UserId).Returns("user-1");
        _userContextMock.Setup(u => u.FamilyId).Returns("family-1");
        _mediatorMock
            .Setup(m => m.QueryAsync(It.IsAny<GetUserByIdQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);
        _mediatorMock
            .Setup(m => m.QueryAsync(It.IsAny<GetProfileByIdQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UserProfile { Id = "profile-familia", OwnerId = "family-1" });

        await sut.InvokeAsync(ctx, _mediatorMock.Object, NovaCache(), NovaPerms(), _userContextMock.Object);

        nextCalled.Should().BeTrue();
    }

    [Fact]
    public async Task InvokeAsync_SystemAdmin_IgnoraValidacaoDePerfil()
    {
        var nextCalled = false;
        var sut = CriarMiddleware(_ => { nextCalled = true; return Task.CompletedTask; });
        var ctx = CriarContexto("/api/pantry", profileIdHeader: "profile-alheio");
        var admin = CriarUsuario("admin-1", Roles.SystemAdmin);
        _userContextMock.Setup(u => u.UserId).Returns("admin-1");
        _mediatorMock
            .Setup(m => m.QueryAsync(It.IsAny<GetUserByIdQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(admin);

        await sut.InvokeAsync(ctx, _mediatorMock.Object, NovaCache(), NovaPerms(), _userContextMock.Object);

        nextCalled.Should().BeTrue();
        _mediatorMock.Verify(
            m => m.QueryAsync(It.IsAny<GetProfileByIdQuery>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task InvokeAsync_PerfilComOwnerIdNull_AceitaComoLegado()
    {
        var nextCalled = false;
        var sut = CriarMiddleware(_ => { nextCalled = true; return Task.CompletedTask; });
        var ctx = CriarContexto("/api/pantry", profileIdHeader: "profile-legado");
        var user = CriarUsuario("user-1");
        _userContextMock.Setup(u => u.UserId).Returns("user-1");
        _userContextMock.Setup(u => u.FamilyId).Returns((string?)null);
        _mediatorMock
            .Setup(m => m.QueryAsync(It.IsAny<GetUserByIdQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);
        _mediatorMock
            .Setup(m => m.QueryAsync(It.IsAny<GetProfileByIdQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UserProfile { Id = "profile-legado", OwnerId = null });

        await sut.InvokeAsync(ctx, _mediatorMock.Object, NovaCache(), NovaPerms(), _userContextMock.Object);

        nextCalled.Should().BeTrue();
    }
}
