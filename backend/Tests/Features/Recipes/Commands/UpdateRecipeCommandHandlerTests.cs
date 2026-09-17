using FluentAssertions;
using HomeSync.Api.Exceptions;
using HomeSync.Api.Features.Recipes;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;
using Moq;

namespace HomeSync.Api.Tests.Features.Recipes.Commands;

public class UpdateRecipeCommandHandlerTests
{
    private const string PerfilAtivo = "profile-1";

    private readonly Mock<IRecipeRepository> _repoMock = new();
    private readonly Mock<IUserContext> _contextMock = new();
    private readonly UpdateRecipeCommandHandler _sut;

    public UpdateRecipeCommandHandlerTests()
    {
        _repoMock.Setup(r => r.Update(It.IsAny<string>(), It.IsAny<Recipe>()));
        _contextMock.Setup(c => c.ActiveProfileId).Returns(PerfilAtivo);
        _sut = new UpdateRecipeCommandHandler(_repoMock.Object, _contextMock.Object);
    }

    /// <summary>
    /// R22-B5: o handler passou a carregar e validar o dono por conta própria (antes a checagem
    /// vivia só no controller), então todo teste precisa de uma receita pré-existente.
    /// </summary>
    private Recipe ExisteReceita(
        string id,
        DateTime? createdAt = null,
        string profileId = PerfilAtivo,
        string? createdByUserId = null)
    {
        var existing = new Recipe
        {
            Id = id,
            Title = "Existente",
            ProfileId = profileId,
            CreatedByUserId = createdByUserId,
            CreatedAt = createdAt ?? DateTime.UtcNow
        };
        _repoMock
            .Setup(r => r.GetByIdAsync(id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(existing);
        return existing;
    }

    [Fact]
    public async Task Handle_DefineProfileIdDoContexto()
    {
        ExisteReceita("recipe-1");
        var recipe = new Recipe { Title = "Torta" };

        await _sut.HandleAsync(new UpdateRecipeCommand("recipe-1", recipe));

        recipe.ProfileId.Should().Be(PerfilAtivo);
    }

    [Fact]
    public async Task Handle_RecalculaMacrosAntesDeAtualizar()
    {
        ExisteReceita("recipe-1");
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
        ExisteReceita("recipe-abc");
        var recipe = new Recipe { Title = "Sopa" };

        await _sut.HandleAsync(new UpdateRecipeCommand("recipe-abc", recipe));

        _repoMock.Verify(r => r.Update("recipe-abc", recipe), Times.Once);
    }

    [Fact]
    public async Task Handle_DevePreservarCreatedAtExistente()
    {
        var dataCriacao = new DateTime(2025, 01, 01, 10, 0, 0, DateTimeKind.Utc);
        ExisteReceita("recipe-abc", dataCriacao);

        var recipe = new Recipe { Title = "Sopa", CreatedAt = default };

        await _sut.HandleAsync(new UpdateRecipeCommand("recipe-abc", recipe));

        recipe.CreatedAt.Should().Be(dataCriacao);
    }

    /// <summary>
    /// R22: autoria é de quem CRIOU. O DTO não carrega CreatedByUserId, então sem preservar do
    /// existente a receita perderia o autor a cada edição — e a exclusão de conta não saberia
    /// mais o que anonimizar.
    /// </summary>
    [Fact]
    public async Task Handle_PreservaAutoriaOriginal()
    {
        ExisteReceita("recipe-abc", createdByUserId: "autor-original");
        var recipe = new Recipe { Title = "Sopa" };

        await _sut.HandleAsync(new UpdateRecipeCommand("recipe-abc", recipe));

        recipe.CreatedByUserId.Should().Be("autor-original");
    }

    [Fact]
    public async Task Handle_ReceitaDeOutroPerfil_LancaForbidden()
    {
        ExisteReceita("recipe-abc", profileId: "outra-familia");
        var recipe = new Recipe { Title = "Sopa" };

        var act = async () => await _sut.HandleAsync(new UpdateRecipeCommand("recipe-abc", recipe));

        await act.Should().ThrowAsync<ForbiddenException>();
        _repoMock.Verify(r => r.Update(It.IsAny<string>(), It.IsAny<Recipe>()), Times.Never);
    }

    [Fact]
    public async Task Handle_ReceitaInexistente_LancaNotFound()
    {
        var recipe = new Recipe { Title = "Sopa" };

        var act = async () => await _sut.HandleAsync(new UpdateRecipeCommand("nao-existe", recipe));

        await act.Should().ThrowAsync<NotFoundException>();
    }
}
