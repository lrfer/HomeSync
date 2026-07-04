using FluentAssertions;
using HomeSync.Api.Features.Shopping;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;
using Moq;

namespace HomeSync.Api.Tests.Features.Shopping.Queries;

public class GetShoppingExpensesQueryHandlerTests
{
    private readonly Mock<IRepository<ShoppingItem>> _repoMock = new();
    private readonly Mock<IUserContext> _contextMock = new();
    private readonly GetShoppingExpensesQueryHandler _sut;

    public GetShoppingExpensesQueryHandlerTests()
    {
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-1");
        _sut = new GetShoppingExpensesQueryHandler(_repoMock.Object, _contextMock.Object);
    }

    [Fact]
    public async Task Handle_SemItens_RetornaTotalZeroEListaVazia()
    {
        _repoMock
            .Setup(r => r.FindReadOnlyAsync(It.IsAny<System.Linq.Expressions.Expression<Func<ShoppingItem, bool>>>()))
            .ReturnsAsync(new List<ShoppingItem>());

        var (total, items) = await _sut.HandleAsync(new GetShoppingExpensesQuery(
            new DateTime(2026, 6, 1), new DateTime(2026, 6, 30)));

        total.Should().Be(0);
        items.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_CalculaTotalComoSomaDePriceVezesQuantity()
    {
        _repoMock
            .Setup(r => r.FindReadOnlyAsync(It.IsAny<System.Linq.Expressions.Expression<Func<ShoppingItem, bool>>>()))
            .ReturnsAsync(new List<ShoppingItem>
            {
                new() { Name = "Leite", Price = 5.0m, Quantity = 2, IsChecked = true, ProfileId = "profile-1",
                        CheckedAt = new DateTime(2026, 6, 10) },
                new() { Name = "Pão",   Price = 3.0m, Quantity = 1, IsChecked = true, ProfileId = "profile-1",
                        CheckedAt = new DateTime(2026, 6, 11) }
            });

        var (total, _) = await _sut.HandleAsync(new GetShoppingExpensesQuery(
            new DateTime(2026, 6, 1), new DateTime(2026, 6, 30)));

        total.Should().BeApproximately(13.0, 0.001); // 5*2 + 3*1
    }

    [Fact]
    public async Task Handle_ItemSemPreco_ContaComoZero()
    {
        _repoMock
            .Setup(r => r.FindReadOnlyAsync(It.IsAny<System.Linq.Expressions.Expression<Func<ShoppingItem, bool>>>()))
            .ReturnsAsync(new List<ShoppingItem>
            {
                new() { Name = "Sal", Price = null, Quantity = 1, IsChecked = true, ProfileId = "profile-1",
                        CheckedAt = new DateTime(2026, 6, 5) }
            });

        var (total, _) = await _sut.HandleAsync(new GetShoppingExpensesQuery(
            new DateTime(2026, 6, 1), new DateTime(2026, 6, 30)));

        total.Should().Be(0);
    }

    [Fact]
    public async Task Handle_RetornaItensOrdenadosPorCheckedAtDescendente()
    {
        var older = new ShoppingItem { Name = "Antigo", Price = 1, Quantity = 1, IsChecked = true,
                                       CheckedAt = new DateTime(2026, 6, 5) };
        var newer = new ShoppingItem { Name = "Novo",   Price = 1, Quantity = 1, IsChecked = true,
                                       CheckedAt = new DateTime(2026, 6, 10) };
        _repoMock
            .Setup(r => r.FindReadOnlyAsync(It.IsAny<System.Linq.Expressions.Expression<Func<ShoppingItem, bool>>>()))
            .ReturnsAsync(new List<ShoppingItem> { older, newer });

        var (_, items) = await _sut.HandleAsync(new GetShoppingExpensesQuery(
            new DateTime(2026, 6, 1), new DateTime(2026, 6, 30)));

        items[0].Name.Should().Be("Novo");
        items[1].Name.Should().Be("Antigo");
    }

    [Fact]
    public async Task Handle_ChamaFindAsyncUmaVez()
    {
        _repoMock
            .Setup(r => r.FindReadOnlyAsync(It.IsAny<System.Linq.Expressions.Expression<Func<ShoppingItem, bool>>>()))
            .ReturnsAsync(new List<ShoppingItem>());

        await _sut.HandleAsync(new GetShoppingExpensesQuery(
            new DateTime(2026, 6, 1), new DateTime(2026, 6, 30)));

        _repoMock.Verify(
            r => r.FindReadOnlyAsync(It.IsAny<System.Linq.Expressions.Expression<Func<ShoppingItem, bool>>>()),
            Times.Once);
    }
}
