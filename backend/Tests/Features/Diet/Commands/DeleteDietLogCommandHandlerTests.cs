using FluentAssertions;
using HomeSync.Api.Features.Diet;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;
using Moq;

namespace HomeSync.Api.Tests.Features.Diet.Commands;

public class DeleteDietLogCommandHandlerTests
{
    private const string ActiveProfile = "profile-1";
    private readonly Mock<IDietLogRepository> _repoMock = new();
    private readonly Mock<IUserContext> _contextMock = new();
    private readonly DeleteDietLogCommandHandler _sut;

    public DeleteDietLogCommandHandlerTests()
    {
        _contextMock.Setup(c => c.ActiveProfileId).Returns(ActiveProfile);
        _sut = new DeleteDietLogCommandHandler(_repoMock.Object, _contextMock.Object);
    }

    [Fact]
    public async Task Handle_DoProprioPerfil_ChamaDeleteAsyncComIdCorreto()
    {
        _repoMock.Setup(r => r.GetByIdAsync("log-abc", It.IsAny<CancellationToken>()))
                 .ReturnsAsync(new DietLog { Id = "log-abc", ProfileId = ActiveProfile });

        await _sut.HandleAsync(new DeleteDietLogCommand("log-abc"));

        _repoMock.Verify(r => r.DeleteAsync("log-abc", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_DeOutroPerfil_LancaForbidden_NaoDeleta()
    {
        // R17-S2: não pode excluir o diário de outro perfil (IDOR).
        _repoMock.Setup(r => r.GetByIdAsync("log-xyz", It.IsAny<CancellationToken>()))
                 .ReturnsAsync(new DietLog { Id = "log-xyz", ProfileId = "outro-perfil" });

        var act = async () => await _sut.HandleAsync(new DeleteDietLogCommand("log-xyz"));

        await act.Should().ThrowAsync<Exceptions.ForbiddenException>();
        _repoMock.Verify(r => r.DeleteAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_LogInexistente_NaoLanca_NaoDeleta()
    {
        _repoMock.Setup(r => r.GetByIdAsync("log-none", It.IsAny<CancellationToken>()))
                 .ReturnsAsync((DietLog?)null);

        await _sut.HandleAsync(new DeleteDietLogCommand("log-none")); // idempotente

        _repoMock.Verify(r => r.DeleteAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_ChamadorSemPerfilAtivo_LogComDono_LancaForbidden()
    {
        // Edge R17-S2 (fail-closed): ActiveProfileId vazio não pode virar bypass da checagem de dono.
        var contextSemPerfil = new Mock<IUserContext>();
        contextSemPerfil.Setup(c => c.ActiveProfileId).Returns(string.Empty);
        var sut = new DeleteDietLogCommandHandler(_repoMock.Object, contextSemPerfil.Object);
        _repoMock.Setup(r => r.GetByIdAsync("log-xyz", It.IsAny<CancellationToken>()))
                 .ReturnsAsync(new DietLog { Id = "log-xyz", ProfileId = "dono-real" });

        var act = async () => await sut.HandleAsync(new DeleteDietLogCommand("log-xyz"));

        await act.Should().ThrowAsync<Exceptions.ForbiddenException>();
        _repoMock.Verify(r => r.DeleteAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_LogLegadoSemDono_Deleta()
    {
        // Log legado (pré-perfis, ProfileId vazio) permanece excluível por qualquer perfil.
        _repoMock.Setup(r => r.GetByIdAsync("log-legado", It.IsAny<CancellationToken>()))
                 .ReturnsAsync(new DietLog { Id = "log-legado", ProfileId = "" });

        await _sut.HandleAsync(new DeleteDietLogCommand("log-legado"));

        _repoMock.Verify(r => r.DeleteAsync("log-legado", It.IsAny<CancellationToken>()), Times.Once);
    }
}
