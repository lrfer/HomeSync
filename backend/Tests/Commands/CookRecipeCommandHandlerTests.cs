using FluentAssertions;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Architecture.Events;
using HomeSync.Api.Commands;
using HomeSync.Api.DomainEvents;
using HomeSync.Api.Exceptions;
using HomeSync.Api.Features.Recipes;
using HomeSync.Api.Models;
using HomeSync.Api.Services;
using Moq;

namespace HomeSync.Api.Tests.Commands;

public class CookRecipeCommandHandlerTests
{
    private readonly Mock<IMediatorBus> _mediatorMock = new();
    private readonly Mock<IUserContext> _contextMock = new();
    private readonly Mock<IDomainEventDispatcher> _dispatcherMock = new();
    private readonly CookRecipeCommandHandler _sut;

    public CookRecipeCommandHandlerTests()
    {
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-1");
        _contextMock.Setup(c => c.UserId).Returns("user-1");
        _contextMock.Setup(c => c.UserName).Returns("Test User");
        _sut = new CookRecipeCommandHandler(_mediatorMock.Object, _contextMock.Object, _dispatcherMock.Object);
    }

    [Fact]
    public async Task Handle_ReceitaNaoEncontrada_LancaNotFoundException()
    {
        _mediatorMock
            .Setup(m => m.QueryAsync<Recipe?>(It.IsAny<GetRecipeByIdQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Recipe?)null);

        await Assert.ThrowsAsync<NotFoundException>(() =>
            _sut.HandleAsync(new CookRecipeCommand("recipe-1", 2)));
    }

    [Fact]
    public async Task Handle_RetornaLogComQuantidadesMultiplicadas()
    {
        var recipe = new Recipe
        {
            Id = "recipe-1",
            Title = "Bolo",
            Servings = 4,
            Ingredients =
            [
                new Ingredient { Name = "Farinha", Quantity = 200, Unit = "g" },
                new Ingredient { Name = "Leite",   Quantity = 100, Unit = "ml" }
            ]
        };
        _mediatorMock
            .Setup(m => m.QueryAsync<Recipe?>(It.IsAny<GetRecipeByIdQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(recipe);

        // 2 porções de uma receita que rende 4 → multiplier = 0.5
        var result = await _sut.HandleAsync(new CookRecipeCommand("recipe-1", 2));

        result.Should().HaveCount(2);
        result[0].Should().Be("100 g de Farinha");
        result[1].Should().Be("50 ml de Leite");
    }

    [Fact]
    public async Task Handle_PublicaRecipeCookedEvent()
    {
        var recipe = new Recipe
        {
            Id = "recipe-1",
            Title = "Bolo",
            Servings = 2,
            Ingredients = [new Ingredient { Name = "Açúcar", Quantity = 100, Unit = "g" }]
        };
        _mediatorMock
            .Setup(m => m.QueryAsync<Recipe?>(It.IsAny<GetRecipeByIdQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(recipe);

        await _sut.HandleAsync(new CookRecipeCommand("recipe-1", 2));

        _dispatcherMock.Verify(d => d.Publish(It.IsAny<RecipeCookedEvent>()), Times.Once);
    }

    [Fact]
    public async Task Handle_ServingsIgualAoOriginal_MultiplicadorUm()
    {
        var recipe = new Recipe
        {
            Id = "recipe-1",
            Title = "Bolo",
            Servings = 4,
            Ingredients = [new Ingredient { Name = "Sal", Quantity = 10, Unit = "g" }]
        };
        _mediatorMock
            .Setup(m => m.QueryAsync<Recipe?>(It.IsAny<GetRecipeByIdQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(recipe);

        var result = await _sut.HandleAsync(new CookRecipeCommand("recipe-1", 4));

        result.Should().HaveCount(1);
        result[0].Should().Be("10 g de Sal");
    }

    [Fact]
    public async Task Handle_ReceitaSemIngredientes_RetornaLogVazio()
    {
        var recipe = new Recipe
        {
            Id = "recipe-1",
            Title = "Bolo Vazio",
            Servings = 1,
            Ingredients = []
        };
        _mediatorMock
            .Setup(m => m.QueryAsync<Recipe?>(It.IsAny<GetRecipeByIdQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(recipe);

        var result = await _sut.HandleAsync(new CookRecipeCommand("recipe-1", 1));

        result.Should().BeEmpty();
    }
}
