using FluentAssertions;
using HomeSync.Api.Features.Recipes;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;
using Moq;

namespace HomeSync.Api.Tests.Features.Recipes.Commands;

public class CreateRecipeCommandHandlerTests
{
    private readonly Mock<IRecipeRepository> _repoMock = new();
    private readonly Mock<IUserContext> _contextMock = new();
    private readonly CreateRecipeCommandHandler _sut;

    public CreateRecipeCommandHandlerTests()
    {
        _repoMock
            .Setup(r => r.CreateAsync(It.IsAny<Recipe>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Recipe r, CancellationToken ct) => r);

        _sut = new CreateRecipeCommandHandler(_repoMock.Object, _contextMock.Object);
    }

    [Fact]
    public async Task Handle_DefineProfileIdDoContexto()
    {
        var profileId = "profile-xyz";
        _contextMock.Setup(c => c.ActiveProfileId).Returns(profileId);

        var recipe = new Recipe { Title = "Frango Grelhado" };
        var result = await _sut.HandleAsync(new CreateRecipeCommand(recipe));

        result.ProfileId.Should().Be(profileId);
    }

    [Fact]
    public async Task Handle_ChamaRepositorioCreateAsync_UmaVez()
    {
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-xyz");

        await _sut.HandleAsync(new CreateRecipeCommand(new Recipe { Title = "Salada" }));

        _repoMock.Verify(r => r.CreateAsync(It.IsAny<Recipe>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_RetornaOMesmaReceita()
    {
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-xyz");

        var recipe = new Recipe { Title = "Strogonoff" };
        var result = await _sut.HandleAsync(new CreateRecipeCommand(recipe));

        result.Should().BeSameAs(recipe);
    }

    [Fact]
    public async Task Handle_RecalculaMacrosAntesDePersistar()
    {
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-xyz");

        var recipe = new Recipe
        {
            Title = "Omelete",
            Ingredients = new List<Ingredient>
            {
                new() { Name = "Ovo", Quantity = 100, MacrosPer100 = new Macros { Calories = 155, Proteins = 13 } }
            }
        };

        var result = await _sut.HandleAsync(new CreateRecipeCommand(recipe));

        // Macros foram calculados (RecalculateMacrosFromIngredients chamado)
        result.Macros.Should().NotBeNull();
        result.Macros!.Calories.Should().BeGreaterThan(0);
    }
}
