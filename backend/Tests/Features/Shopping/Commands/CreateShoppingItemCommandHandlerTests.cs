using FluentAssertions;
using HomeSync.Api.Architecture.Events;
using HomeSync.Api.DomainEvents;
using HomeSync.Api.Features.Shopping;
using HomeSync.Api.Features.Shopping.Services;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;
using Moq;

namespace HomeSync.Api.Tests.Features.Shopping.Commands;

public class CreateShoppingItemCommandHandlerTests
{
    private readonly Mock<IRepository<ShoppingItem>> _repoMock = new();
    private readonly Mock<IDomainEventDispatcher> _dispatcherMock = new();
    private readonly Mock<IUserContext> _contextMock = new();
    private readonly Mock<IShoppingTagResolver> _tagResolverMock = new();
    private readonly CreateShoppingItemCommandHandler _sut;

    public CreateShoppingItemCommandHandlerTests()
    {
        _repoMock
            .Setup(r => r.CreateAsync(It.IsAny<ShoppingItem>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((ShoppingItem s, CancellationToken ct) => s);
        _sut = new CreateShoppingItemCommandHandler(_repoMock.Object, _dispatcherMock.Object, _tagResolverMock.Object, _contextMock.Object);
    }

    [Fact]
    public async Task Handle_DefineProfileIdDoContexto()
    {
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-1");
        _contextMock.Setup(c => c.UserId).Returns("user-1");
        var item = new ShoppingItem { Name = "Leite", Quantity = 1, Unit = "L" };

        var result = await _sut.HandleAsync(new CreateShoppingItemCommand(item));

        result.ProfileId.Should().Be("profile-1");
    }

    [Fact]
    public async Task Handle_DefineCreatedAtComoUtcNow()
    {
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-1");
        _contextMock.Setup(c => c.UserId).Returns("user-1");
        var antes = DateTime.UtcNow;
        var item = new ShoppingItem { Name = "Pão", Quantity = 1, Unit = "unidade" };

        await _sut.HandleAsync(new CreateShoppingItemCommand(item));

        item.CreatedAt.Should().BeOnOrAfter(antes).And.BeOnOrBefore(DateTime.UtcNow);
    }

    [Fact]
    public async Task Handle_ChamaCreateAsyncUmaVez()
    {
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-1");
        _contextMock.Setup(c => c.UserId).Returns("user-1");

        await _sut.HandleAsync(new CreateShoppingItemCommand(new ShoppingItem { Name = "Arroz" }));

        _repoMock.Verify(r => r.CreateAsync(It.IsAny<ShoppingItem>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_PublicaShoppingItemCreatedEvent()
    {
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-1");
        _contextMock.Setup(c => c.UserId).Returns("user-1");
        _contextMock.Setup(c => c.UserName).Returns("Ana");

        await _sut.HandleAsync(new CreateShoppingItemCommand(new ShoppingItem { Name = "Queijo", Quantity = 200, Unit = "g" }));

        _dispatcherMock.Verify(d => d.Publish(It.IsAny<IDomainEvent>()), Times.Once);
    }

    [Fact]
    public async Task Handle_UsaFamilyIdNoEvento_QuandoFamilyIdDisponivel()
    {
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-1");
        _contextMock.Setup(c => c.UserId).Returns("user-1");
        _contextMock.Setup(c => c.FamilyId).Returns("family-99");
        _contextMock.Setup(c => c.UserName).Returns("Carlos");

        ShoppingItemCreatedEvent? capturedEvent = null;
        _dispatcherMock
            .Setup(d => d.Publish(It.IsAny<IDomainEvent>()))
            .Callback<IDomainEvent>(e => capturedEvent = e as ShoppingItemCreatedEvent);

        await _sut.HandleAsync(new CreateShoppingItemCommand(new ShoppingItem { Name = "Café", Quantity = 500, Unit = "g" }));

        capturedEvent.Should().NotBeNull();
        capturedEvent!.ProfileId.Should().Be("family-99");
    }
}
