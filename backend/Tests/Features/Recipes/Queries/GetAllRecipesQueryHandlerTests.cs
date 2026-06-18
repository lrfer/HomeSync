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
            .Setup(r => r.FindAsync(It.IsAny<Expression<Func<Recipe, bool>>>()))
            .ReturnsAsync([
                new Recipe { Title = "Bolo", ProfileId = "profile-1", CreatedAt = DateTime.UtcNow },
            ]);

        var result = await _sut.HandleAsync(new GetAllRecipesQuery());

        result.Should().HaveCount(1);
        result[0].Title.Should().Be("Bolo");
    }

    [Fact]
    public async Task Handle_RetornaOrdenadoPorCreatedAtDesc()
    {
        var agora = DateTime.UtcNow;
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-1");
        _repoMock
            .Setup(r => r.FindAsync(It.IsAny<Expression<Func<Recipe, bool>>>()))
            .ReturnsAsync([
                new Recipe { Title = "Antiga", ProfileId = "profile-1", CreatedAt = agora.AddDays(-5) },
                new Recipe { Title = "Nova",   ProfileId = "profile-1", CreatedAt = agora.AddDays(-1) },
            ]);

        var result = await _sut.HandleAsync(new GetAllRecipesQuery());

        result[0].Title.Should().Be("Nova");
        result[1].Title.Should().Be("Antiga");
    }

    [Fact]
    public async Task Handle_SemReceitas_RetornaListaVazia()
    {
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-1");
        _repoMock
            .Setup(r => r.FindAsync(It.IsAny<Expression<Func<Recipe, bool>>>()))
            .ReturnsAsync([]);

        var result = await _sut.HandleAsync(new GetAllRecipesQuery());

        result.Should().BeEmpty();
    }
}
