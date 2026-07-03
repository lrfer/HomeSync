using System.Linq.Expressions;
using FluentAssertions;
using HomeSync.Api.Features.Recipes;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;
using Moq;

namespace HomeSync.Api.Tests.Features.Recipes.Queries;

public class GetAllRecipesQueryHandlerTests
{
    private readonly Mock<IRecipeRepository> _repoMock = new();
    private readonly Mock<IUserContext> _contextMock = new();
    private readonly GetAllRecipesQueryHandler _sut;

    public GetAllRecipesQueryHandlerTests()
    {
        _sut = new GetAllRecipesQueryHandler(_repoMock.Object, _contextMock.Object);
    }

    [Fact]
    public async Task Handle_FiltraPorActiveProfileId()
    {
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-1");
        _repoMock
            .Setup(r => r.FindReadOnlyAsync(It.IsAny<ISpecification<Recipe>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                new Recipe { Title = "Bolo", ProfileId = "profile-1", CreatedAt = DateTime.UtcNow },
            ]);

        var result = await _sut.HandleAsync(new GetAllRecipesQuery());

        result.Items.Should().HaveCount(1);
        result.Items[0].Title.Should().Be("Bolo");
    }

    [Fact]
    public async Task Handle_RetornaOrdenadoPorCreatedAtDesc()
    {
        var agora = DateTime.UtcNow;
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-1");
        _repoMock
            .Setup(r => r.FindReadOnlyAsync(It.IsAny<ISpecification<Recipe>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                new Recipe { Title = "Nova",   ProfileId = "profile-1", CreatedAt = agora.AddDays(-1) },
                new Recipe { Title = "Antiga", ProfileId = "profile-1", CreatedAt = agora.AddDays(-5) },
            ]);

        var result = await _sut.HandleAsync(new GetAllRecipesQuery());

        result.Items[0].Title.Should().Be("Nova");
        result.Items[1].Title.Should().Be("Antiga");
    }

    [Fact]
    public async Task Handle_SemReceitas_RetornaListaVazia()
    {
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-1");
        _repoMock
            .Setup(r => r.FindReadOnlyAsync(It.IsAny<ISpecification<Recipe>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        var result = await _sut.HandleAsync(new GetAllRecipesQuery());

        result.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_ComPaginacao_RetornaResultadoPaginado()
    {
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-1");
        _repoMock
            .Setup(r => r.CountAsync(It.IsAny<ISpecification<Recipe>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(15);
        _repoMock
            .Setup(r => r.FindReadOnlyAsync(It.IsAny<ISpecification<Recipe>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                new Recipe { Title = "Bolo 1", ProfileId = "profile-1", CreatedAt = DateTime.UtcNow }
            ]);

        var result = await _sut.HandleAsync(new GetAllRecipesQuery(Page: 2, PageSize: 10));

        result.Items.Should().HaveCount(1);
        result.CurrentPage.Should().Be(2);
        result.PageSize.Should().Be(10);
        result.TotalItems.Should().Be(15);
        result.TotalPages.Should().Be(2);
    }

    [Fact]
    public async Task Handle_ComTokenCancelado_LancaOperationCanceledException()
    {
        var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        var act = async () => await _sut.HandleAsync(new GetAllRecipesQuery(), cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }
}
