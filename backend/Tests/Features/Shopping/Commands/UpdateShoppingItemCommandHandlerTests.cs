using FluentAssertions;
using HomeSync.Api.Architecture.Events;
using HomeSync.Api.DomainEvents;
using HomeSync.Api.Features.Shopping;
using HomeSync.Api.Features.Shopping.Services;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;
using Moq;
using System.Linq.Expressions;

namespace HomeSync.Api.Tests.Features.Shopping.Commands;

public class UpdateShoppingItemCommandHandlerTests
{
    private readonly Mock<IRepository<ShoppingItem>> _repoMock = new();
    private readonly Mock<IDomainEventDispatcher> _dispatcherMock = new();
    private readonly Mock<IUserContext> _contextMock = new();
    private readonly Mock<IShoppingTagResolver> _tagResolverMock = new();

    public UpdateShoppingItemCommandHandlerTests()
    {
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-1");
        _contextMock.Setup(c => c.UserId).Returns("user-1");
        _contextMock.Setup(c => c.UserName).Returns("Ana");
    }

    private UpdateShoppingItemCommandHandler CreateSut() =>
        new(_repoMock.Object, _dispatcherMock.Object, _tagResolverMock.Object, _contextMock.Object);

    [Fact]
    public async Task Handle_ItemNaoEncontrado_NaoPublicaEvento_ChamaUpdateAsync()
    {
        _repoMock.Setup(r => r.GetByIdAsync("item-1", It.IsAny<CancellationToken>())).ReturnsAsync((ShoppingItem?)null);
        var sut = CreateSut();

        await sut.HandleAsync(new UpdateShoppingItemCommand("item-1", new ShoppingItem { Name = "Leite" }));

        _dispatcherMock.Verify(d => d.Publish(It.IsAny<IDomainEvent>()), Times.Never);
        _repoMock.Verify(r => r.Update("item-1", It.IsAny<ShoppingItem>()), Times.Once);
    }

    [Fact]
    public async Task Handle_IsCheckedSemAlteracao_PublicaShoppingItemEditedEvent()
    {
        var existing = new ShoppingItem { Id = "item-1", Name = "Leite", IsChecked = false };
        _repoMock.Setup(r => r.GetByIdAsync("item-1", It.IsAny<CancellationToken>())).ReturnsAsync(existing);
        var sut = CreateSut();
        ShoppingItemEditedEvent? captured = null;
        _dispatcherMock
            .Setup(d => d.Publish(It.IsAny<IDomainEvent>()))
            .Callback<IDomainEvent>(e => captured = e as ShoppingItemEditedEvent);

        await sut.HandleAsync(new UpdateShoppingItemCommand("item-1", new ShoppingItem { Name = "Leite", IsChecked = false }));

        captured.Should().NotBeNull();
        captured!.ItemName.Should().Be("Leite");
    }

    [Fact]
    public async Task Handle_IsCheckedNaoMuda_RecebendoCheckedAtNulo_PreservaExistingCheckedAt()
    {
        var dtChecked = new DateTime(2025, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        var existing = new ShoppingItem { Id = "item-1", Name = "Leite", IsChecked = true, CheckedAt = dtChecked };
        _repoMock.Setup(r => r.GetByIdAsync("item-1", It.IsAny<CancellationToken>())).ReturnsAsync(existing);
        var sut = CreateSut();
        
        var dto = new ShoppingItem { Name = "Leite", IsChecked = true, CheckedAt = null };

        await sut.HandleAsync(new UpdateShoppingItemCommand("item-1", dto));

        dto.CheckedAt.Should().Be(dtChecked);
    }

    [Fact]
    public async Task Handle_IsCheckedSemAlteracao_ChamaUpdateAsync()
    {
        var existing = new ShoppingItem { Id = "item-1", IsChecked = true };
        _repoMock.Setup(r => r.GetByIdAsync("item-1", It.IsAny<CancellationToken>())).ReturnsAsync(existing);
        var sut = CreateSut();

        await sut.HandleAsync(new UpdateShoppingItemCommand("item-1", new ShoppingItem { IsChecked = true }));

        _repoMock.Verify(r => r.Update("item-1", It.IsAny<ShoppingItem>()), Times.Once);
    }

    [Fact]
    public async Task Handle_ToggleParaUnchecked_PublicaShoppingItemCheckedEvent()
    {
        var existing = new ShoppingItem { Id = "item-1", Name = "Arroz", IsChecked = true };
        _repoMock.Setup(r => r.GetByIdAsync("item-1", It.IsAny<CancellationToken>())).ReturnsAsync(existing);
        var sut = CreateSut();
        ShoppingItemCheckedEvent? captured = null;
        _dispatcherMock
            .Setup(d => d.Publish(It.IsAny<IDomainEvent>()))
            .Callback<IDomainEvent>(e => captured = e as ShoppingItemCheckedEvent);

        await sut.HandleAsync(new UpdateShoppingItemCommand("item-1", new ShoppingItem { Name = "Arroz", IsChecked = false }));

        captured.Should().NotBeNull();
        captured!.IsChecked.Should().BeFalse();
        captured.ItemName.Should().Be("Arroz");
    }

    [Fact]
    public async Task Handle_ToggleParaUnchecked_ChamaUpdateAsync()
    {
        var existing = new ShoppingItem { Id = "item-1", IsChecked = true };
        _repoMock.Setup(r => r.GetByIdAsync("item-1", It.IsAny<CancellationToken>())).ReturnsAsync(existing);
        var sut = CreateSut();

        await sut.HandleAsync(new UpdateShoppingItemCommand("item-1", new ShoppingItem { IsChecked = false }));

        _repoMock.Verify(r => r.Update("item-1", It.IsAny<ShoppingItem>()), Times.Once);
    }

    [Fact]
    public async Task Handle_ToggleParaChecked_NomeVazio_PublicaCheckedEvent()
    {
        var existing = new ShoppingItem { Id = "item-1", Name = "", IsChecked = false };
        _repoMock.Setup(r => r.GetByIdAsync("item-1", It.IsAny<CancellationToken>())).ReturnsAsync(existing);
        var sut = CreateSut();
        ShoppingItemCheckedEvent? captured = null;
        _dispatcherMock
            .Setup(d => d.Publish(It.IsAny<IDomainEvent>()))
            .Callback<IDomainEvent>(e => captured = e as ShoppingItemCheckedEvent);

        await sut.HandleAsync(new UpdateShoppingItemCommand("item-1", new ShoppingItem { Name = "", IsChecked = true }));

        captured.Should().NotBeNull();
        captured!.IsChecked.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_ToggleParaChecked_PassaActiveProfileIdNoEvento()
    {
        var existing = new ShoppingItem { Id = "item-1", Name = "Leite", IsChecked = false };
        _repoMock.Setup(r => r.GetByIdAsync("item-1", It.IsAny<CancellationToken>())).ReturnsAsync(existing);
        var sut = CreateSut();
        ShoppingItemCheckedEvent? captured = null;
        _dispatcherMock
            .Setup(d => d.Publish(It.IsAny<IDomainEvent>()))
            .Callback<IDomainEvent>(e => captured = e as ShoppingItemCheckedEvent);

        await sut.HandleAsync(new UpdateShoppingItemCommand("item-1", new ShoppingItem { Name = "Leite", IsChecked = true }));

        captured!.ActiveProfileId.Should().Be("profile-1");
    }

    [Fact]
    public async Task Handle_DefineProfileIdDoContexto()
    {
        var existing = new ShoppingItem { Id = "item-1", IsChecked = false };
        _repoMock.Setup(r => r.GetByIdAsync("item-1", It.IsAny<CancellationToken>())).ReturnsAsync(existing);
        var sut = CreateSut();
        ShoppingItem? capturedItem = null;
        _repoMock
            .Setup(r => r.Update(It.IsAny<string>(), It.IsAny<ShoppingItem>()))
            .Callback<string, ShoppingItem>((_, s) => capturedItem = s);

        await sut.HandleAsync(new UpdateShoppingItemCommand("item-1", new ShoppingItem { IsChecked = false }));

        capturedItem!.ProfileId.Should().Be("profile-1");
    }
}
