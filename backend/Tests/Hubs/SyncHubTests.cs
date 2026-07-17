using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using HomeSync.Api.Hubs;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.SignalR;
using Moq;

namespace HomeSync.Api.Tests.Hubs;

// R20-T6/B1: cobertura da autorização de grupo do SyncHub. Foco no fix B1 (usuário solo entra
// no grupo do próprio perfil) e na proteção cross-família (join alheio é bloqueado).
public class SyncHubTests
{
    private static ClaimsPrincipal PrincipalCom(string userId)
    {
        var identity = new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, userId) }, "Test");
        return new ClaimsPrincipal(identity);
    }

    private static (SyncHub Hub, Mock<IGroupManager> Groups) CriarHub(string userId)
    {
        var groups = new Mock<IGroupManager>();
        var context = new Mock<HubCallerContext>();
        context.Setup(c => c.User).Returns(PrincipalCom(userId));
        context.Setup(c => c.ConnectionId).Returns("conn-1");

        // GetHttpContext() faz Features.Get<IHttpContextFeature>()?.HttpContext — com a coleção
        // vazia retorna null, então IsUserInFamily cai no `return false` para família alheia
        // (sem cache de permissões nem mediator para resolvê-la).
        context.Setup(c => c.Features).Returns(new FeatureCollection());

        var hub = new SyncHub { Context = context.Object, Groups = groups.Object };
        return (hub, groups);
    }

    [Fact]
    public async Task JoinFamilyGroup_ComProprioUserId_UsuarioSolo_EntraNoGrupo()
    {
        // R20-B1: para usuário sem família, o grupo de broadcast é o próprio UserId (ActiveProfileId).
        var (hub, groups) = CriarHub("user-1");

        await hub.JoinFamilyGroup("user-1");

        groups.Verify(g => g.AddToGroupAsync("conn-1", "user-1", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task JoinFamilyGroup_ComFamiliaAlheia_NaoEntraNoGrupo()
    {
        var (hub, groups) = CriarHub("user-1");

        await hub.JoinFamilyGroup("familia-da-vitima");

        groups.Verify(g => g.AddToGroupAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task JoinFamilyGroup_FamilyIdVazio_NaoEntraNoGrupo()
    {
        var (hub, groups) = CriarHub("user-1");

        await hub.JoinFamilyGroup("");

        groups.Verify(g => g.AddToGroupAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
