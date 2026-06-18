using HomeSync.Api.Architecture.Events;
using HomeSync.Api.DomainEvents;
using HomeSync.Api.Features.Shopping;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;
using Moq;

namespace HomeSync.Api.Tests.Features.Shopping.Commands;

public class DeleteShoppingItemCommandHandlerTests
{
    private readonly Mock<IRepository<ShoppingItem>> _repoMock = new();
    private readonly Mock<IDomainEventDispatcher> _dispatcherMock = new();
    private readonly Mock<IUserContext> _contextMock = new();
    private readonly DeleteShoppingItemCommandHandler _sut;

    public DeleteShoppingItemCommandHandlerTests()
    {
        _sut = new DeleteShoppingItemCommandHandler(_repoMock.Object, _dispatcherMock.Object, _contextMock.Object);
    }

    [Fact]
    public async Task Handle_ItemNaoEncontrado_NaoChamaDeleteNemPublicaEvento()
    {
        _repoMock
            .Setup(r => r.GetByIdAsync(It.IsAny<string>()))
            .ReturnsAsync((ShoppingItem?)null);

        await _sut.HandleAsync(new DeleteShoppingItemCommand("item-1"));

        _repoMock.Verify(r => r.DeleteAsync(It.IsAny<string>()), Times.Never);
        _dispatcherMock.Verify(d => d.Publish(It.IsAny<IDomainEvent>()), Times.Never);
    }

    [Fact]
    public async Task Handle_ItemEncontrado_ChamaDeleteAsync()
    {
        var item = new ShoppingItem { Id = "item-1", Name = "Manteiga" };
        _repoMock.Setup(r => r.GetByIdAsync("item-1")).ReturnsAsync(item);
        _repoMock.Setup(r => r.DeleteAsync("item-1")).Returns(Task.CompletedTask);
        _contextMock.Setup(c => c.UserId).Returns("user-1");

        await _sut.HandleAsync(new DeleteShoppingItemCommand("item-1"));

        _repoMock.Verify(r => r.DeleteAsync("item-1"), Times.Once);
    }

    [Fact]
    public async Task Handle_ItemEncontrado_PublicaShoppingItemDeletedEvent()
    {
        var item = new ShoppingItem { Id = "item-1", Name = "Banana" };
        _repoMock.Setup(r => r.GetByIdAsync("item-1")).ReturnsAsync(item);
        _repoMock.Setup(r => r.DeleteAsync(It.IsAny<string>())).Returns(Task.CompletedTask);
        _contextMock.Setup(c => c.UserId).Returns("user-1");
        _contextMock.Setup(c => c.UserName).Returns("Pedro");

        await _sut.HandleAsync(new DeleteShoppingItemCommand("item-1"));

        _dispatcherMock.Verify(d => d.Publish(It.IsAny<IDomainEvent>()), Times.Once);
    }
}
