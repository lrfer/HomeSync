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

public class CreateShoppingItemsBatchCommandHandlerTests
{
    private readonly Mock<IRepository<ShoppingItem>> _repoMock = new();
    private readonly Mock<IDomainEventDispatcher> _dispatcherMock = new();
    private readonly Mock<IUserContext> _contextMock = new();
    private readonly Mock<IShoppingTagResolver> _tagResolverMock = new();
    private readonly CreateShoppingItemsBatchCommandHandler _sut;

    public CreateShoppingItemsBatchCommandHandlerTests()
    {
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-1");
        _contextMock.Setup(c => c.UserId).Returns("user-1");
        _contextMock.Setup(c => c.UserName).Returns("Ana");
        _sut = new CreateShoppingItemsBatchCommandHandler(_repoMock.Object, _dispatcherMock.Object, _tagResolverMock.Object, _contextMock.Object);
    }

    [Fact]
    public async Task Handle_ListaNula_RetornaImediatamente()
    {
        await _sut.HandleAsync(new CreateShoppingItemsBatchCommand(null!));

        _repoMock.Verify(r => r.CreateBatchAsync(It.IsAny<IEnumerable<ShoppingItem>>()), Times.Never);
        _dispatcherMock.Verify(d => d.Publish(It.IsAny<IDomainEvent>()), Times.Never);
    }

    [Fact]
    public async Task Handle_ListaVazia_RetornaImediatamente()
    {
        await _sut.HandleAsync(new CreateShoppingItemsBatchCommand(new List<ShoppingItem>()));

        _repoMock.Verify(r => r.CreateBatchAsync(It.IsAny<IEnumerable<ShoppingItem>>()), Times.Never);
        _dispatcherMock.Verify(d => d.Publish(It.IsAny<IDomainEvent>()), Times.Never);
    }

    [Fact]
    public async Task Handle_DefineProfileIdParaCadaItem()
    {
        var items = new List<ShoppingItem> { new() { Name = "Leite" }, new() { Name = "Pão" } };

        await _sut.HandleAsync(new CreateShoppingItemsBatchCommand(items));

        items.Should().AllSatisfy(i => i.ProfileId.Should().Be("profile-1"));
    }

    [Fact]
    public async Task Handle_DefineCreatedAtParaCadaItem()
    {
        var antes = DateTime.UtcNow;
        var items = new List<ShoppingItem> { new() { Name = "Arroz" }, new() { Name = "Feijão" } };

        await _sut.HandleAsync(new CreateShoppingItemsBatchCommand(items));

        items.Should().AllSatisfy(i =>
            i.CreatedAt.Should().BeOnOrAfter(antes).And.BeOnOrBefore(DateTime.UtcNow));
    }

    [Fact]
    public async Task Handle_ChamaCreateBatchAsyncUmaVez()
    {
        var items = new List<ShoppingItem> { new() { Name = "Café" } };

        await _sut.HandleAsync(new CreateShoppingItemsBatchCommand(items));

        _repoMock.Verify(r => r.CreateBatchAsync(It.IsAny<IEnumerable<ShoppingItem>>()), Times.Once);
    }

    [Fact]
    public async Task Handle_PublicaShoppingItemsBatchImportedEventComCountCorreto()
    {
        var items = new List<ShoppingItem> { new() { Name = "A" }, new() { Name = "B" }, new() { Name = "C" } };
        ShoppingItemsBatchImportedEvent? captured = null;
        _dispatcherMock
            .Setup(d => d.Publish(It.IsAny<IDomainEvent>()))
            .Callback<IDomainEvent>(e => captured = e as ShoppingItemsBatchImportedEvent);

        await _sut.HandleAsync(new CreateShoppingItemsBatchCommand(items));

        captured.Should().NotBeNull();
        captured!.Count.Should().Be(3);
    }

    [Fact]
    public async Task Handle_UsaFamilyIdNoEvento_QuandoFamilyIdDisponivel()
    {
        _contextMock.Setup(c => c.FamilyId).Returns("family-42");
        var items = new List<ShoppingItem> { new() { Name = "X" } };
        ShoppingItemsBatchImportedEvent? captured = null;
        _dispatcherMock
            .Setup(d => d.Publish(It.IsAny<IDomainEvent>()))
            .Callback<IDomainEvent>(e => captured = e as ShoppingItemsBatchImportedEvent);

        await _sut.HandleAsync(new CreateShoppingItemsBatchCommand(items));

        captured!.ProfileId.Should().Be("family-42");
    }
}
