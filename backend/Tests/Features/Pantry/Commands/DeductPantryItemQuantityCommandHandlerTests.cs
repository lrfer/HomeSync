using FluentAssertions;
using HomeSync.Api.Exceptions;
using HomeSync.Api.Features.Pantry;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using Moq;

namespace HomeSync.Api.Tests.Features.Pantry.Commands;

public class DeductPantryItemQuantityCommandHandlerTests
{
    private readonly Mock<IRepository<PantryItem>> _repoMock = new();
    private readonly DeductPantryItemQuantityCommandHandler _sut;

    public DeductPantryItemQuantityCommandHandlerTests()
    {
        _sut = new DeductPantryItemQuantityCommandHandler(_repoMock.Object);
    }

    [Fact]
    public async Task Handle_ItemNaoEncontrado_NaoChamaUpdateAsync()
    {
        _repoMock
            .Setup(r => r.GetByIdAsync(It.IsAny<string>()))
            .ReturnsAsync((PantryItem?)null);

        await _sut.HandleAsync(new DeductPantryItemQuantityCommand("item-1", 100));

        _repoMock.Verify(r => r.UpdateAsync(It.IsAny<string>(), It.IsAny<PantryItem>()), Times.Never);
    }

    [Fact]
    public async Task Handle_QuantidadeJaZerada_NaoChamaUpdateAsync()
    {
        _repoMock
            .Setup(r => r.GetByIdAsync(It.IsAny<string>()))
            .ReturnsAsync(new PantryItem { Id = "item-1", Name = "Arroz", Quantity = 0 });

        await _sut.HandleAsync(new DeductPantryItemQuantityCommand("item-1", 100));

        _repoMock.Verify(r => r.UpdateAsync(It.IsAny<string>(), It.IsAny<PantryItem>()), Times.Never);
    }

    [Fact]
    public async Task Handle_DeducaoComSucesso_ChamaUpdateAsyncUmaVez()
    {
        var item = new PantryItem { Id = "item-1", Name = "Leite", Quantity = 1000, Unit = "ml" };
        _repoMock
            .Setup(r => r.GetByIdAsync("item-1"))
            .ReturnsAsync(item);
        _repoMock
            .Setup(r => r.UpdateAsync("item-1", item))
            .Returns(Task.CompletedTask);

        await _sut.HandleAsync(new DeductPantryItemQuantityCommand("item-1", 200));

        _repoMock.Verify(r => r.UpdateAsync("item-1", item), Times.Once);
    }

    [Fact]
    public async Task Handle_DeducaoComSucesso_ReducQuantidadeCorretamente()
    {
        var item = new PantryItem { Id = "item-1", Name = "Farinha", Quantity = 500, Unit = "g" };
        _repoMock
            .Setup(r => r.GetByIdAsync("item-1"))
            .ReturnsAsync(item);
        _repoMock
            .Setup(r => r.UpdateAsync(It.IsAny<string>(), It.IsAny<PantryItem>()))
            .Returns(Task.CompletedTask);

        await _sut.HandleAsync(new DeductPantryItemQuantityCommand("item-1", 150));

        item.Quantity.Should().Be(350);
    }

    // R17-B2: o handler NÃO tem mais retry próprio (era código morto — SaveChanges só ocorre no
    // MediatorBus/UoW após o handler). A concorrência é resolvida pela OCC real (Version bump) que
    // vira ConflictException no EfUnitOfWork. Aqui só garantimos que o handler chama UpdateAsync 1x.
    [Fact]
    public async Task Handle_DeducaoValida_ChamaUpdateAsyncUmaUnicaVez_SemRetry()
    {
        var item = new PantryItem { Id = "item-1", Name = "Feijão", Quantity = 5000, Unit = "g" };
        _repoMock
            .Setup(r => r.GetByIdAsync(It.IsAny<string>()))
            .ReturnsAsync(item);
        _repoMock
            .Setup(r => r.UpdateAsync(It.IsAny<string>(), It.IsAny<PantryItem>()))
            .Returns(Task.CompletedTask);

        await _sut.HandleAsync(new DeductPantryItemQuantityCommand("item-1", 100));

        _repoMock.Verify(r => r.UpdateAsync(It.IsAny<string>(), It.IsAny<PantryItem>()), Times.Once);
    }
}
