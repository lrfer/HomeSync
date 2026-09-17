using FluentAssertions;
using HomeSync.Api.Exceptions;
using HomeSync.Api.Features.Pantry;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;
using Moq;

namespace HomeSync.Api.Tests.Features.Pantry.Commands;

public class DeductPantryItemQuantityCommandHandlerTests
{
    private const string PerfilAtivo = "perfil-1";

    private readonly Mock<IRepository<PantryItem>> _repoMock = new();
    private readonly Mock<IUserContext> _userContextMock = new();
    private readonly DeductPantryItemQuantityCommandHandler _sut;

    public DeductPantryItemQuantityCommandHandlerTests()
    {
        _userContextMock.Setup(u => u.ActiveProfileId).Returns(PerfilAtivo);
        _sut = new DeductPantryItemQuantityCommandHandler(_repoMock.Object, _userContextMock.Object);
    }

    /// <summary>
    /// R22-B5: a checagem de dono passou a viver no handler (antes só no controller). Item de
    /// outra família agora é Forbidden mesmo que o caller não tenha pré-validado.
    /// </summary>
    [Fact]
    public async Task Handle_ItemDeOutroPerfil_LancaForbidden()
    {
        _repoMock
            .Setup(r => r.GetByIdAsync(It.IsAny<string>()))
            .ReturnsAsync(new PantryItem { Id = "item-1", Name = "Arroz", Quantity = 500, ProfileId = "outra-familia" });

        var act = async () => await _sut.HandleAsync(new DeductPantryItemQuantityCommand("item-1", 100));

        await act.Should().ThrowAsync<ForbiddenException>();
        _repoMock.Verify(r => r.Update(It.IsAny<string>(), It.IsAny<PantryItem>()), Times.Never);
    }

    /// <summary>
    /// R22-B2: baixa de zero não pode gravar. A checagem antiga chamava DeductQuantity DENTRO da
    /// condição, mutando UpdatedAt na entidade rastreada mesmo ao "não salvar".
    /// </summary>
    [Fact]
    public async Task Handle_QuantidadeZero_NaoMutaItem()
    {
        var item = new PantryItem { Id = "item-1", Name = "Arroz", Quantity = 500, ProfileId = PerfilAtivo };
        var updatedAtOriginal = item.UpdatedAt;
        _repoMock.Setup(r => r.GetByIdAsync(It.IsAny<string>())).ReturnsAsync(item);

        await _sut.HandleAsync(new DeductPantryItemQuantityCommand("item-1", 0));

        item.Quantity.Should().Be(500);
        item.UpdatedAt.Should().Be(updatedAtOriginal);
        _repoMock.Verify(r => r.Update(It.IsAny<string>(), It.IsAny<PantryItem>()), Times.Never);
    }

    [Fact]
    public async Task Handle_ItemNaoEncontrado_NaoChamaUpdateAsync()
    {
        _repoMock
            .Setup(r => r.GetByIdAsync(It.IsAny<string>()))
            .ReturnsAsync((PantryItem?)null);

        await _sut.HandleAsync(new DeductPantryItemQuantityCommand("item-1", 100));

        _repoMock.Verify(r => r.Update(It.IsAny<string>(), It.IsAny<PantryItem>()), Times.Never);
    }

    [Fact]
    public async Task Handle_QuantidadeJaZerada_NaoChamaUpdateAsync()
    {
        _repoMock
            .Setup(r => r.GetByIdAsync(It.IsAny<string>()))
            .ReturnsAsync(new PantryItem { Id = "item-1", Name = "Arroz", Quantity = 0, ProfileId = PerfilAtivo });

        await _sut.HandleAsync(new DeductPantryItemQuantityCommand("item-1", 100));

        _repoMock.Verify(r => r.Update(It.IsAny<string>(), It.IsAny<PantryItem>()), Times.Never);
    }

    [Fact]
    public async Task Handle_DeducaoComSucesso_ChamaUpdateAsyncUmaVez()
    {
        var item = new PantryItem { Id = "item-1", Name = "Leite", Quantity = 1000, Unit = "ml", ProfileId = PerfilAtivo };
        _repoMock
            .Setup(r => r.GetByIdAsync("item-1"))
            .ReturnsAsync(item);
        _repoMock
            .Setup(r => r.Update("item-1", item));

        await _sut.HandleAsync(new DeductPantryItemQuantityCommand("item-1", 200));

        _repoMock.Verify(r => r.Update("item-1", item), Times.Once);
    }

    [Fact]
    public async Task Handle_DeducaoComSucesso_ReducQuantidadeCorretamente()
    {
        var item = new PantryItem { Id = "item-1", Name = "Farinha", Quantity = 500, Unit = "g", ProfileId = PerfilAtivo };
        _repoMock
            .Setup(r => r.GetByIdAsync("item-1"))
            .ReturnsAsync(item);
        _repoMock
            .Setup(r => r.Update(It.IsAny<string>(), It.IsAny<PantryItem>()));

        await _sut.HandleAsync(new DeductPantryItemQuantityCommand("item-1", 150));

        item.Quantity.Should().Be(350);
    }

    // R17-B2: o handler NÃO tem mais retry próprio (era código morto — SaveChanges só ocorre no
    // MediatorBus/UoW após o handler). A concorrência é resolvida pela OCC real (Version→xmin do
    // Postgres, commit `6d1344f`) que vira ConflictException no EfUnitOfWork; o conflito real é
    // coberto pelos ConcurrencyIntegrationTests. Aqui só garantimos que o handler chama UpdateAsync 1x.
    [Fact]
    public async Task Handle_DeducaoValida_ChamaUpdateAsyncUmaUnicaVez_SemRetry()
    {
        var item = new PantryItem { Id = "item-1", Name = "Feijão", Quantity = 5000, Unit = "g", ProfileId = PerfilAtivo };
        _repoMock
            .Setup(r => r.GetByIdAsync(It.IsAny<string>()))
            .ReturnsAsync(item);
        _repoMock
            .Setup(r => r.Update(It.IsAny<string>(), It.IsAny<PantryItem>()));

        await _sut.HandleAsync(new DeductPantryItemQuantityCommand("item-1", 100));

        _repoMock.Verify(r => r.Update(It.IsAny<string>(), It.IsAny<PantryItem>()), Times.Once);
    }
}
