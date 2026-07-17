using FluentAssertions;
using HomeSync.Api.Features.Auth.Commands;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;
using Moq;

namespace HomeSync.Api.Tests.Features.Auth.Commands;

public class UpdateProfileCommandHandlerTests
{
    private readonly Mock<IRepository<UserProfile>> _repoMock = new();
    private readonly Mock<IUserContext> _contextMock = new();
    private readonly UpdateProfileCommandHandler _sut;

    public UpdateProfileCommandHandlerTests()
    {
        _sut = new UpdateProfileCommandHandler(_repoMock.Object, _contextMock.Object);
    }

    [Fact]
    public async Task Handle_PreservaOwnerId_QuandoComandoChegaComOwnerIdNulo()
    {
        // Regressão IDOR: o UserProfileDto não carrega OwnerId, então o comando chega com
        // OwnerId=null; sem preservar, o perfil viraria "legado" (OwnerId==null) = acessível
        // por TODOS os usuários de qualquer família.
        var existing = new UserProfile { Id = "p1", Name = "Antigo", OwnerId = "owner-1" };
        _contextMock.Setup(c => c.FamilyId).Returns((string?)null);
        _contextMock.Setup(c => c.UserId).Returns("owner-1");
        _repoMock.Setup(r => r.GetByIdAsync("p1", It.IsAny<CancellationToken>())).ReturnsAsync(existing);

        var incoming = new UserProfile { Id = "p1", Name = "Novo", OwnerId = null };
        await _sut.HandleAsync(new UpdateProfileCommand("p1", incoming));

        incoming.OwnerId.Should().Be("owner-1");
        _repoMock.Verify(r => r.Update("p1", It.Is<UserProfile>(p => p.OwnerId == "owner-1")), Times.Once);
    }

    [Fact]
    public async Task Handle_LancaNotFound_QuandoPerfilNaoEhDoDono()
    {
        var existing = new UserProfile { Id = "p1", Name = "Alheio", OwnerId = "outro-owner" };
        _contextMock.Setup(c => c.FamilyId).Returns((string?)null);
        _contextMock.Setup(c => c.UserId).Returns("owner-1");
        _repoMock.Setup(r => r.GetByIdAsync("p1", It.IsAny<CancellationToken>())).ReturnsAsync(existing);

        var act = async () => await _sut.HandleAsync(
            new UpdateProfileCommand("p1", new UserProfile { Id = "p1", OwnerId = null }));

        await act.Should().ThrowAsync<HomeSync.Api.Exceptions.NotFoundException>();
        _repoMock.Verify(r => r.Update(It.IsAny<string>(), It.IsAny<UserProfile>()), Times.Never);
    }
}
