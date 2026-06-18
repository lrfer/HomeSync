using FluentAssertions;
using HomeSync.Api.Architecture.Events;
using HomeSync.Api.DomainEvents;
using HomeSync.Api.Features.Shopping;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;
using Moq;
using System.Linq.Expressions;

namespace HomeSync.Api.Tests.Features.Shopping.Commands;

public class ClearCompletedShoppingItemsCommandHandlerTests
{
    private readonly Mock<IRepository<ShoppingItem>> _repoMock = new();
    private readonly Mock<IDomainEventDispatcher> _dispatcherMock = new();
    private readonly Mock<IUserContext> _contextMock = new();
    private readonly ClearCompletedShoppingItemsCommandHandler _sut;

    public ClearCompletedShoppingItemsCommandHandlerTests()
    {
        _repoMock
            .Setup(r => r.DeleteManyAsync(It.IsAny<Expression<Func<ShoppingItem, bool>>>()))
            .Returns(Task.CompletedTask);
        _sut = new ClearCompletedShoppingItemsCommandHandler(_repoMock.Object, _dispatcherMock.Object, _contextMock.Object);
    }

    [Fact]
    public async Task Handle_ChamaDeleteManyAsyncUmaVez()
    {
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-1");
        _contextMock.Setup(c => c.UserId).Returns("user-1");

        await _sut.HandleAsync(new ClearCompletedShoppingItemsCommand());

        _repoMock.Verify(
            r => r.DeleteManyAsync(It.IsAny<Expression<Func<ShoppingItem, bool>>>()),
            Times.Once);
    }

    [Fact]
    public async Task Handle_PublicaShoppingItemsClearedEvent()
    {
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-1");
        _contextMock.Setup(c => c.UserId).Returns("user-1");
        _contextMock.Setup(c => c.UserName).Returns("Carla");

        await _sut.HandleAsync(new ClearCompletedShoppingItemsCommand());

        _dispatcherMock.Verify(d => d.Publish(It.IsAny<IDomainEvent>()), Times.Once);
    }

    [Fact]
    public async Task Handle_UsaFamilyIdNoEvento_QuandoFamilyIdDisponivel()
    {
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-1");
        _contextMock.Setup(c => c.UserId).Returns("user-1");
        _contextMock.Setup(c => c.FamilyId).Returns("family-5");
        _contextMock.Setup(c => c.UserName).Returns("Família Silva");

        ShoppingItemsClearedEvent? capturedEvent = null;
        _dispatcherMock
            .Setup(d => d.Publish(It.IsAny<IDomainEvent>()))
            .Callback<IDomainEvent>(e => capturedEvent = e as ShoppingItemsClearedEvent);

        await _sut.HandleAsync(new ClearCompletedShoppingItemsCommand());

        capturedEvent.Should().NotBeNull();
        capturedEvent!.ProfileId.Should().Be("family-5");
    }
}
