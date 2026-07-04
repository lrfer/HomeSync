using FluentAssertions;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.DTOs.Requests;
using HomeSync.Api.Features.Auth;
using HomeSync.Api.Features.Auth.Commands;
using HomeSync.Api.Features.Auth.Services;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;
using HomeSync.Api.Services.Implementations;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace HomeSync.Api.Tests.Features.Auth.Commands;

/// <summary>
/// R13-QA1: garante que os caminhos de mutação de papel/família invalidam o cache de
/// permissões — sem isso, um usuário rebaixado/removido manteria acesso por até 30 min.
/// </summary>
public class UserPermissionsInvalidationTests
{
    private static IUserPermissionsCache NovaPerms(out IDistributedCache backing)
    {
        backing = new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions()));
        return new UserPermissionsCache(backing, NullLogger<UserPermissionsCache>.Instance);
    }

    [Fact]
    public async Task UpdateMemberRole_InvalidaCacheDoAlvo()
    {
        var perms = NovaPerms(out _);
        await perms.SetAsync("target", new CachedUserPermissions(Roles.Member, new List<string> { "pantry" }, "fam-1"));

        var repo = new Mock<IRepository<User>>();
        repo.Setup(r => r.GetByIdAsync("admin", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new User { Id = "admin", Role = Roles.SystemAdmin, AllowedTabs = new List<string>() });
        repo.Setup(r => r.GetByIdAsync("target", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new User { Id = "target", Role = Roles.Member, FamilyId = "fam-1", AllowedTabs = new List<string> { "pantry" } });
        repo.Setup(r => r.Update(It.IsAny<string>(), It.IsAny<User>()));

        var sut = new UpdateMemberRoleCommandHandler(repo.Object, perms);
        var request = new UpdateMemberRequest { Role = Roles.FamilyAdmin, AllowedTabs = new List<string> { "pantry", "recipes" } };

        await sut.HandleAsync(new UpdateMemberRoleCommand("admin", "target", request));

        (await perms.TryGetAsync("target")).Should().BeNull();
    }

    [Fact]
    public async Task LeaveFamily_InvalidaCacheDoUsuario()
    {
        var perms = NovaPerms(out _);
        await perms.SetAsync("u-1", new CachedUserPermissions(Roles.Member, new List<string> { "pantry" }, "fam-1"));

        var mediator = new Mock<IMediatorBus>();
        // Membro comum (não FamilyAdmin) → não dispara transferência de admin.
        mediator.Setup(m => m.QueryAsync(It.IsAny<GetUserByIdQuery>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new User { Id = "u-1", Role = Roles.Member, FamilyId = "fam-1", AllowedTabs = new List<string> { "pantry" } });
        var userRepo = new Mock<IRepository<User>>();
        var transfer = new Mock<IFamilyAdminTransferService>();

        var sut = new LeaveFamilyCommandHandler(mediator.Object, userRepo.Object, perms, transfer.Object);

        await sut.HandleAsync(new LeaveFamilyCommand("u-1"), CancellationToken.None);

        // R17-B4: grava direto pelo repositório (não mais via UpdateUserCommand no bus).
        userRepo.Verify(r => r.Update("u-1", It.IsAny<User>()), Times.Once);
        (await perms.TryGetAsync("u-1")).Should().BeNull();
    }

    [Fact]
    public async Task RemoveFromFamily_InvalidaCacheDoAlvo()
    {
        var perms = NovaPerms(out _);
        await perms.SetAsync("target", new CachedUserPermissions(Roles.Member, new List<string> { "pantry" }, "fam-1"));

        var repo = new Mock<IRepository<User>>();
        repo.Setup(r => r.GetByIdAsync("admin", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new User { Id = "admin", Role = Roles.SystemAdmin, AllowedTabs = new List<string>() });
        repo.Setup(r => r.GetByIdAsync("target", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new User { Id = "target", Role = Roles.Member, FamilyId = "fam-1", AllowedTabs = new List<string> { "pantry" } });
        repo.Setup(r => r.Update(It.IsAny<string>(), It.IsAny<User>()));
        // Alvo é Member (não FamilyAdmin) → a transferência de admin não é acionada.
        var transfer = new Mock<IFamilyAdminTransferService>();

        var sut = new RemoveFromFamilyCommandHandler(repo.Object, perms, transfer.Object);

        await sut.HandleAsync(new RemoveFromFamilyCommand("admin", "target"));

        (await perms.TryGetAsync("target")).Should().BeNull();
    }

    [Fact]
    public async Task RemoveFromFamily_AlvoFamilyAdmin_AcionaTransferenciaViaServico()
    {
        // R17-B4: quando o alvo é FamilyAdmin, a transferência ocorre pelo SERVIÇO
        // (mesmo escopo/UoW), não por um SendAsync aninhado no bus.
        var perms = NovaPerms(out _);
        await perms.SetAsync("target", new CachedUserPermissions(Roles.FamilyAdmin, new List<string> { "remove_member" }, "fam-1"));

        var repo = new Mock<IRepository<User>>();
        repo.Setup(r => r.GetByIdAsync("admin", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new User { Id = "admin", Role = Roles.SystemAdmin, AllowedTabs = new List<string>() });
        repo.Setup(r => r.GetByIdAsync("target", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new User { Id = "target", Role = Roles.FamilyAdmin, FamilyId = "fam-1", AllowedTabs = new List<string> { "remove_member" } });
        repo.Setup(r => r.Update(It.IsAny<string>(), It.IsAny<User>()));
        var transfer = new Mock<IFamilyAdminTransferService>();

        var sut = new RemoveFromFamilyCommandHandler(repo.Object, perms, transfer.Object);

        await sut.HandleAsync(new RemoveFromFamilyCommand("admin", "target"));

        transfer.Verify(t => t.HandleAsync("target", "fam-1", It.IsAny<CancellationToken>()), Times.Once);
        (await perms.TryGetAsync("target")).Should().BeNull();
    }
}
