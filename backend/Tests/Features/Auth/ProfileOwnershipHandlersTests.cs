using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using HomeSync.Api.Features.Auth;
using HomeSync.Api.Features.Auth.Commands;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;
using Moq;
using Xunit;

namespace HomeSync.Api.Tests.Features.Auth;

// R17-S1: a autorização de perfil (dono) vive nos handlers/query, não no controller.
// Chamador = dono "u1" (FamilyId nulo → ownerId = UserId).
public class ProfileOwnershipHandlersTests
{
    private readonly Mock<IRepository<UserProfile>> _repo = new();
    private readonly Mock<IUserContext> _ctx = new();

    public ProfileOwnershipHandlersTests()
    {
        _ctx.Setup(c => c.UserId).Returns("u1");
        _ctx.Setup(c => c.FamilyId).Returns((string?)null);
    }

    private void SetupProfile(string id, string? ownerId)
        => _repo.Setup(r => r.GetByIdAsync(id, It.IsAny<CancellationToken>()))
                .ReturnsAsync(ownerId == "MISSING" ? null : new UserProfile { Id = id, OwnerId = ownerId });

    // ── GetOwnedProfileByIdQueryHandler ──

    [Theory]
    [InlineData("u1")]   // do próprio dono
    [InlineData(null)]   // legado (retrocompat)
    public async Task GetOwned_PerfilDoDonoOuLegado_Retorna(string? ownerId)
    {
        SetupProfile("pf1", ownerId);
        var sut = new GetOwnedProfileByIdQueryHandler(_repo.Object, _ctx.Object);

        var result = await sut.HandleAsync(new GetOwnedProfileByIdQuery("pf1"));

        result.Should().NotBeNull();
        result!.Id.Should().Be("pf1");
    }

    [Fact]
    public async Task GetOwned_PerfilDeOutroDono_RetornaNull()
    {
        SetupProfile("pfX", "outro-dono");
        var sut = new GetOwnedProfileByIdQueryHandler(_repo.Object, _ctx.Object);

        var result = await sut.HandleAsync(new GetOwnedProfileByIdQuery("pfX"));

        result.Should().BeNull(); // fecha IDOR de leitura
    }

    [Fact]
    public async Task GetOwned_Inexistente_RetornaNull()
    {
        SetupProfile("pfN", "MISSING");
        var sut = new GetOwnedProfileByIdQueryHandler(_repo.Object, _ctx.Object);

        (await sut.HandleAsync(new GetOwnedProfileByIdQuery("pfN"))).Should().BeNull();
    }

    // ── UpdateProfileCommandHandler ──

    [Fact]
    public async Task Update_PerfilDoDono_ChamaUpdate()
    {
        SetupProfile("pf1", "u1");
        var sut = new UpdateProfileCommandHandler(_repo.Object, _ctx.Object);

        await sut.HandleAsync(new UpdateProfileCommand("pf1", new UserProfile { Id = "pf1", Name = "Novo" }));

        _repo.Verify(r => r.UpdateAsync("pf1", It.IsAny<UserProfile>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Update_PerfilDeOutroDono_LancaNotFound_NaoAtualiza()
    {
        SetupProfile("pfX", "outro-dono");
        var sut = new UpdateProfileCommandHandler(_repo.Object, _ctx.Object);

        var act = async () => await sut.HandleAsync(new UpdateProfileCommand("pfX", new UserProfile { Id = "pfX" }));

        await act.Should().ThrowAsync<Exceptions.NotFoundException>();
        _repo.Verify(r => r.UpdateAsync(It.IsAny<string>(), It.IsAny<UserProfile>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Update_Inexistente_LancaNotFound()
    {
        SetupProfile("pfN", "MISSING");
        var sut = new UpdateProfileCommandHandler(_repo.Object, _ctx.Object);

        var act = async () => await sut.HandleAsync(new UpdateProfileCommand("pfN", new UserProfile { Id = "pfN" }));

        await act.Should().ThrowAsync<Exceptions.NotFoundException>();
    }

    // ── DeleteProfileCommandHandler ──

    [Fact]
    public async Task Delete_PerfilDoDono_ChamaDelete()
    {
        SetupProfile("pf1", "u1");
        var sut = new DeleteProfileCommandHandler(_repo.Object, _ctx.Object);

        await sut.HandleAsync(new DeleteProfileCommand("pf1"));

        _repo.Verify(r => r.DeleteAsync("pf1", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Delete_PerfilDeOutroDono_LancaNotFound_NaoDeleta()
    {
        SetupProfile("pfX", "outro-dono");
        var sut = new DeleteProfileCommandHandler(_repo.Object, _ctx.Object);

        var act = async () => await sut.HandleAsync(new DeleteProfileCommand("pfX"));

        await act.Should().ThrowAsync<Exceptions.NotFoundException>();
        _repo.Verify(r => r.DeleteAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
