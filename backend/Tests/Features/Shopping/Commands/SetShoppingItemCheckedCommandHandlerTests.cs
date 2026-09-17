using FluentAssertions;
using HomeSync.Api.Architecture.Events;
using HomeSync.Api.DomainEvents;
using HomeSync.Api.Exceptions;
using HomeSync.Api.Features.Shopping;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;
using Moq;

namespace HomeSync.Api.Tests.Features.Shopping.Commands;

public class SetShoppingItemCheckedCommandHandlerTests
{
    private readonly Mock<IRepository<ShoppingItem>> _repoMock = new();
    private readonly Mock<IDomainEventDispatcher> _dispatcherMock = new();
    private readonly Mock<IUserContext> _contextMock = new();

    public SetShoppingItemCheckedCommandHandlerTests()
    {
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-1");
        _contextMock.Setup(c => c.UserId).Returns("user-1");
        _contextMock.Setup(c => c.UserName).Returns("Ana");
    }

    private SetShoppingItemCheckedCommandHandler CreateSut() =>
        new(_repoMock.Object, _dispatcherMock.Object, _contextMock.Object);

    [Fact]
    public async Task Handle_ItemNaoEncontrado_LancaNotFound()
    {
        _repoMock.Setup(r => r.GetByIdAsync("item-1", It.IsAny<CancellationToken>())).ReturnsAsync((ShoppingItem?)null);

        var act = () => CreateSut().HandleAsync(new SetShoppingItemCheckedCommand("item-1", true));

        await act.Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task Handle_ItemDeOutroPerfil_LancaForbidden()
    {
        _repoMock.Setup(r => r.GetByIdAsync("item-1", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ShoppingItem { Id = "item-1", Name = "Leite", ProfileId = "outro-perfil" });

        var act = () => CreateSut().HandleAsync(new SetShoppingItemCheckedCommand("item-1", true));

        await act.Should().ThrowAsync<ForbiddenException>();
        _repoMock.Verify(r => r.Update(It.IsAny<string>(), It.IsAny<ShoppingItem>()), Times.Never);
    }

    [Fact]
    public async Task Handle_Marca_SoMudaIsCheckedECheckedAt_PreservandoOResto()
    {
        var existing = new ShoppingItem { Id = "item-1", Name = "Leite", ProfileId = "profile-1", Price = 7.5m, Quantity = 2, TagId = "tag-x", IsChecked = false };
        _repoMock.Setup(r => r.GetByIdAsync("item-1", It.IsAny<CancellationToken>())).ReturnsAsync(existing);

        await CreateSut().HandleAsync(new SetShoppingItemCheckedCommand("item-1", true));

        existing.IsChecked.Should().BeTrue();
        existing.CheckedAt.Should().NotBeNull();
        // O ponto do comando: preço, quantidade e categoria NÃO são tocados (o PUT completo sobrescrevia).
        existing.Price.Should().Be(7.5m);
        existing.Quantity.Should().Be(2);
        existing.TagId.Should().Be("tag-x");
        _repoMock.Verify(r => r.Update("item-1", existing), Times.Once);
    }

    [Fact]
    public async Task Handle_Marca_PublicaShoppingItemCheckedEvent()
    {
        var existing = new ShoppingItem { Id = "item-1", Name = "Arroz", ProfileId = "profile-1", IsChecked = false };
        _repoMock.Setup(r => r.GetByIdAsync("item-1", It.IsAny<CancellationToken>())).ReturnsAsync(existing);
        ShoppingItemCheckedEvent? captured = null;
        _dispatcherMock.Setup(d => d.Publish(It.IsAny<IDomainEvent>()))
            .Callback<IDomainEvent>(e => captured = e as ShoppingItemCheckedEvent);

        await CreateSut().HandleAsync(new SetShoppingItemCheckedCommand("item-1", true));

        captured.Should().NotBeNull();
        captured!.ItemName.Should().Be("Arroz");
        captured.IsChecked.Should().BeTrue();
        captured.ActiveProfileId.Should().Be("profile-1");
    }

    [Fact]
    public async Task Handle_Desmarca_LimpaCheckedAt()
    {
        var existing = new ShoppingItem { Id = "item-1", Name = "Arroz", ProfileId = "profile-1", IsChecked = true, CheckedAt = DateTime.UtcNow };
        _repoMock.Setup(r => r.GetByIdAsync("item-1", It.IsAny<CancellationToken>())).ReturnsAsync(existing);

        await CreateSut().HandleAsync(new SetShoppingItemCheckedCommand("item-1", false));

        existing.IsChecked.Should().BeFalse();
        existing.CheckedAt.Should().BeNull();
    }

    [Fact]
    public async Task Handle_EstadoJaIgual_NaoEscreveNemPublica()
    {
        var existing = new ShoppingItem { Id = "item-1", Name = "Arroz", ProfileId = "profile-1", IsChecked = true };
        _repoMock.Setup(r => r.GetByIdAsync("item-1", It.IsAny<CancellationToken>())).ReturnsAsync(existing);

        await CreateSut().HandleAsync(new SetShoppingItemCheckedCommand("item-1", true));

        _repoMock.Verify(r => r.Update(It.IsAny<string>(), It.IsAny<ShoppingItem>()), Times.Never);
        _dispatcherMock.Verify(d => d.Publish(It.IsAny<IDomainEvent>()), Times.Never);
    }
}
