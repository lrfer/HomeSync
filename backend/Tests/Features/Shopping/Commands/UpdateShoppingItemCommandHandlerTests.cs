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
    public async Task Handle_ToggleParaUnchecked_ChamaUpdateAsync()
    {
        var existing = new ShoppingItem { Id = "item-1", IsChecked = true };
        _repoMock.Setup(r => r.GetByIdAsync("item-1", It.IsAny<CancellationToken>())).ReturnsAsync(existing);
        var sut = CreateSut();

        await sut.HandleAsync(new UpdateShoppingItemCommand("item-1", new ShoppingItem { IsChecked = false }));

        _repoMock.Verify(r => r.Update("item-1", It.IsAny<ShoppingItem>()), Times.Once);
    }

    // ── R24-B1: marcação só por PATCH /check ─────────────────────────

    [Fact]
    public async Task Handle_PutComTelaDesatualizada_NaoDesmarcaItemMarcadoPorOutroComprador()
    {
        // B marcou o item; A, ainda sem o aviso do SignalR, edita o preço mandando IsChecked=false.
        var marcadoEm = new DateTime(2026, 9, 18, 10, 0, 0, DateTimeKind.Utc);
        var existing = new ShoppingItem { Id = "item-1", Name = "Arroz", IsChecked = true, CheckedAt = marcadoEm };
        _repoMock.Setup(r => r.GetByIdAsync("item-1", It.IsAny<CancellationToken>())).ReturnsAsync(existing);
        ShoppingItem? gravado = null;
        _repoMock.Setup(r => r.Update(It.IsAny<string>(), It.IsAny<ShoppingItem>()))
            .Callback<string, ShoppingItem>((_, s) => gravado = s);
        var eventos = new List<IDomainEvent>();
        _dispatcherMock.Setup(d => d.Publish(It.IsAny<IDomainEvent>())).Callback<IDomainEvent>(eventos.Add);

        await CreateSut().HandleAsync(new UpdateShoppingItemCommand("item-1",
            new ShoppingItem { Name = "Arroz", Price = 9.90m, IsChecked = false }));

        gravado!.IsChecked.Should().BeTrue("a marcação de outro comprador não some por uma edição");
        gravado.CheckedAt.Should().Be(marcadoEm);
        gravado.Price.Should().Be(9.90m);
        eventos.Should().ContainSingle().Which.Should().BeOfType<ShoppingItemEditedEvent>();
    }

    [Fact]
    public async Task Handle_PutComIsCheckedTrue_NaoMarca()
    {
        var existing = new ShoppingItem { Id = "item-1", Name = "Leite", IsChecked = false };
        _repoMock.Setup(r => r.GetByIdAsync("item-1", It.IsAny<CancellationToken>())).ReturnsAsync(existing);
        ShoppingItem? gravado = null;
        _repoMock.Setup(r => r.Update(It.IsAny<string>(), It.IsAny<ShoppingItem>()))
            .Callback<string, ShoppingItem>((_, s) => gravado = s);

        await CreateSut().HandleAsync(new UpdateShoppingItemCommand("item-1", new ShoppingItem { Name = "Leite", IsChecked = true }));

        gravado!.IsChecked.Should().BeFalse("marcar é só por PATCH /check");
        _dispatcherMock.Verify(d => d.Publish(It.IsAny<ShoppingItemCheckedEvent>()), Times.Never);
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
