using FluentAssertions;
using HomeSync.Api.Features.Pantry;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Repositories.Specifications;
using HomeSync.Api.Services;
using Moq;

namespace HomeSync.Api.Tests.Features.Pantry.Queries;

public class GetExpiringPantryItemsQueryHandlerTests
{
    private readonly Mock<IRepository<PantryItem>> _repoMock = new();
    private readonly Mock<IUserContext> _contextMock = new();
    private readonly GetExpiringPantryItemsQueryHandler _sut;

    public GetExpiringPantryItemsQueryHandlerTests()
    {
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-1");
        _sut = new GetExpiringPantryItemsQueryHandler(_repoMock.Object, _contextMock.Object);
    }

    [Fact]
    public async Task Handle_RetornaItensOrdenadosPorExpirationDateAscendente()
    {
        var soon    = new PantryItem { Name = "Em breve", ExpirationDate = DateTime.UtcNow.AddDays(1) };
        var later   = new PantryItem { Name = "Mais tarde", ExpirationDate = DateTime.UtcNow.AddDays(5) };
        _repoMock
            .Setup(r => r.FindReadOnlyAsync(It.IsAny<ISpecification<PantryItem>>()))
            .ReturnsAsync(new List<PantryItem> { soon, later });

        var result = await _sut.HandleAsync(new GetExpiringPantryItemsQuery(7));

        result[0].Name.Should().Be("Em breve");
        result[1].Name.Should().Be("Mais tarde");
    }

    [Fact]
    public async Task Handle_SemItensExpirados_RetornaListaVazia()
    {
        _repoMock
            .Setup(r => r.FindReadOnlyAsync(It.IsAny<ISpecification<PantryItem>>()))
            .ReturnsAsync(new List<PantryItem>());

        var result = await _sut.HandleAsync(new GetExpiringPantryItemsQuery(7));

        result.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_UsaSpecification_ChamaFindAsyncUmaVez()
    {
        _repoMock
            .Setup(r => r.FindReadOnlyAsync(It.IsAny<ISpecification<PantryItem>>()))
            .ReturnsAsync(new List<PantryItem>());

        await _sut.HandleAsync(new GetExpiringPantryItemsQuery(3));

        _repoMock.Verify(r => r.FindReadOnlyAsync(It.IsAny<ISpecification<PantryItem>>()), Times.Once);
    }

    [Fact]
    public async Task Handle_RetornaItensCorretos()
    {
        var item = new PantryItem { Name = "Iogurte", ExpirationDate = DateTime.UtcNow.AddDays(2) };
        _repoMock
            .Setup(r => r.FindReadOnlyAsync(It.IsAny<ISpecification<PantryItem>>()))
            .ReturnsAsync(new List<PantryItem> { item });

        var result = await _sut.HandleAsync(new GetExpiringPantryItemsQuery(7));

        result.Should().HaveCount(1);
        result[0].Name.Should().Be("Iogurte");
    }
}
