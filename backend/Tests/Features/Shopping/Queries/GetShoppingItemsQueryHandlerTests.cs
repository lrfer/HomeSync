using System.Linq.Expressions;
using FluentAssertions;
using HomeSync.Api.Features.Shopping;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;
using Moq;

namespace HomeSync.Api.Tests.Features.Shopping.Queries;

public class GetShoppingItemsQueryHandlerTests
{
    private readonly Mock<IRepository<ShoppingItem>> _repoMock = new();
    private readonly Mock<IUserContext> _contextMock = new();
    private readonly GetShoppingItemsQueryHandler _sut;

    public GetShoppingItemsQueryHandlerTests()
    {
        _sut = new GetShoppingItemsQueryHandler(_repoMock.Object, _contextMock.Object);
    }

    [Fact]
    public async Task Handle_RetornaItensNaoMarcadosAntesDeMarcados()
    {
        var agora = DateTime.UtcNow;
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-1");
        _repoMock
            .Setup(r => r.FindReadOnlyAsync(It.IsAny<Expression<Func<ShoppingItem, bool>>>()))
            .ReturnsAsync([
                new ShoppingItem { Name = "Leite",  IsChecked = true,  CreatedAt = agora.AddMinutes(-5) },
                new ShoppingItem { Name = "Pão",    IsChecked = false, CreatedAt = agora.AddMinutes(-1) },
                new ShoppingItem { Name = "Queijo", IsChecked = false, CreatedAt = agora.AddMinutes(-3) },
            ]);

        var result = await _sut.HandleAsync(new GetShoppingItemsQuery());

        result.Should().HaveCount(3);
        result[0].IsChecked.Should().BeFalse();
        result[1].IsChecked.Should().BeFalse();
        result[2].IsChecked.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_ItensNaoMarcadosOrdenadosPorCreatedAtDesc()
    {
        var agora = DateTime.UtcNow;
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-1");
        _repoMock
            .Setup(r => r.FindReadOnlyAsync(It.IsAny<Expression<Func<ShoppingItem, bool>>>()))
            .ReturnsAsync([
                new ShoppingItem { Name = "A", IsChecked = false, CreatedAt = agora.AddMinutes(-10) },
                new ShoppingItem { Name = "B", IsChecked = false, CreatedAt = agora.AddMinutes(-1) },
            ]);

        var result = await _sut.HandleAsync(new GetShoppingItemsQuery());

        result[0].Name.Should().Be("B");
        result[1].Name.Should().Be("A");
    }

    [Fact]
    public async Task Handle_SemItens_RetornaListaVazia()
    {
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-1");
        _repoMock
            .Setup(r => r.FindReadOnlyAsync(It.IsAny<Expression<Func<ShoppingItem, bool>>>()))
            .ReturnsAsync([]);

        var result = await _sut.HandleAsync(new GetShoppingItemsQuery());

        result.Should().BeEmpty();
    }
}
