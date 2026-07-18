using FluentAssertions;
using HomeSync.Api.Features.Recipes;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;
using Moq;

namespace HomeSync.Api.Tests.Features.Recipes.Commands;

public class UpdateRecipeCommandHandlerTests
{
    private readonly Mock<IRecipeRepository> _repoMock = new();
    private readonly Mock<IUserContext> _contextMock = new();
    private readonly UpdateRecipeCommandHandler _sut;

    public UpdateRecipeCommandHandlerTests()
    {
        _repoMock
            .Setup(r => r.Update(It.IsAny<string>(), It.IsAny<Recipe>()));
        _sut = new UpdateRecipeCommandHandler(_repoMock.Object, _contextMock.Object);
    }

    [Fact]
    public async Task Handle_DefineProfileIdDoContexto()
    {
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-99");
        var recipe = new Recipe { Title = "Torta" };

        await _sut.HandleAsync(new UpdateRecipeCommand("recipe-1", recipe));

        recipe.ProfileId.Should().Be("profile-99");
    }

    [Fact]
    public async Task Handle_RecalculaMacrosAntesDeAtualizar()
    {
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-1");
        var recipe = new Recipe
        {
            Title = "Pão",
            Ingredients =
            [
                new Ingredient
                {
                    Name = "Farinha",
                    Quantity = 100,
                    MacrosPer100 = new Macros { Calories = 350, Proteins = 10, Carbs = 70, Fats = 2 }
                }
            ]
        };

        await _sut.HandleAsync(new UpdateRecipeCommand("recipe-1", recipe));

        recipe.Macros.Should().NotBeNull();
        recipe.Macros!.Calories.Should().Be(350);
        recipe.Macros.Proteins.Should().Be(10);
    }

    [Fact]
    public async Task Handle_ChamaUpdateAsyncComIdCorreto()
    {
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-1");
        var recipe = new Recipe { Title = "Sopa" };

        await _sut.HandleAsync(new UpdateRecipeCommand("recipe-abc", recipe));

        _repoMock.Verify(r => r.Update("recipe-abc", recipe), Times.Once);
    }

    [Fact]
    public async Task Handle_DevePreservarCreatedAtExistente()
    {
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-1");
        var dataCriacao = new DateTime(2025, 01, 01, 10, 0, 0, DateTimeKind.Utc);
        
        var existing = new Recipe { Title = "Sopa Antiga", CreatedAt = dataCriacao };
        _repoMock.Setup(r => r.GetByIdAsync("recipe-abc", It.IsAny<CancellationToken>())).ReturnsAsync(existing);

        var recipe = new Recipe { Title = "Sopa", CreatedAt = default };

        await _sut.HandleAsync(new UpdateRecipeCommand("recipe-abc", recipe));

        recipe.CreatedAt.Should().Be(dataCriacao);
    }
}
