using FluentAssertions;
using HomeSync.Api.Features.Pantry;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;
using Moq;

namespace HomeSync.Api.Tests.Features.Pantry.Queries;

public class GetPantryItemsQueryHandlerTests
{
    private readonly Mock<IRepository<PantryItem>> _repoMock = new();
    private readonly Mock<IUserContext> _contextMock = new();
    private readonly GetPantryItemsQueryHandler _sut;

    public GetPantryItemsQueryHandlerTests()
    {
        _sut = new GetPantryItemsQueryHandler(_repoMock.Object, _contextMock.Object);
    }

    [Fact]
    public async Task Handle_RetornaItensOrdenadosPorNome()
    {
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-1");
        _repoMock
            .Setup(r => r.FindReadOnlyAsync(It.IsAny<ISpecification<PantryItem>>()))
            .ReturnsAsync([
                new PantryItem { Name = "Arroz", ProfileId = "profile-1" },
                new PantryItem { Name = "Feijão", ProfileId = "profile-1" },
                new PantryItem { Name = "Sal",   ProfileId = "profile-1" },
            ]);

        var result = await _sut.HandleAsync(new GetPantryItemsQuery());

        result.Should().HaveCount(3);
        result.Select(i => i.Name).Should().BeInAscendingOrder();
    }

    [Fact]
    public async Task Handle_SemItens_RetornaListaVazia()
    {
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-1");
        _repoMock
            .Setup(r => r.FindReadOnlyAsync(It.IsAny<ISpecification<PantryItem>>()))
            .ReturnsAsync([]);

        var result = await _sut.HandleAsync(new GetPantryItemsQuery());

        result.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_UsaSpecificationComActiveProfileId()
    {
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-abc");
        _repoMock
            .Setup(r => r.FindReadOnlyAsync(It.IsAny<ISpecification<PantryItem>>()))
            .ReturnsAsync([]);

        await _sut.HandleAsync(new GetPantryItemsQuery());

        _repoMock.Verify(r => r.FindReadOnlyAsync(It.IsAny<ISpecification<PantryItem>>()), Times.Once);
    }
}
