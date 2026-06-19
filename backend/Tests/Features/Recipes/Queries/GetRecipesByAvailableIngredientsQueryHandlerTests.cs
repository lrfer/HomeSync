using FluentAssertions;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Features.Recipes;
using HomeSync.Api.Models;
using Moq;

namespace HomeSync.Api.Tests.Features.Recipes.Queries;

public class GetRecipesByAvailableIngredientsQueryHandlerTests
{
    private readonly Mock<IMediatorBus> _mediatorMock = new();
    private readonly GetRecipesByAvailableIngredientsQueryHandler _sut;

    private static Recipe MakeRecipe(string title, params (string name, double qty)[] ingredients) =>
        new()
        {
            Id = Guid.NewGuid().ToString(),
            Title = title,
            Ingredients = ingredients.Select(i => new Ingredient { Name = i.name, Quantity = i.qty }).ToList()
        };

    private static PantryItem MakePantry(string name, double qty) =>
        new() { Name = name, Quantity = qty };

    public GetRecipesByAvailableIngredientsQueryHandlerTests()
    {
        _sut = new GetRecipesByAvailableIngredientsQueryHandler(_mediatorMock.Object, new HomeSync.Api.Features.Recipes.Services.RecipeAvailabilityCalculator());
    }

    [Fact]
    public async Task Handle_ExactMatch_TodosIngredientesDisponiveis_RetornaReceita()
    {
        var recipe = MakeRecipe("Omelete", ("ovo", 2), ("sal", 5));
        _mediatorMock
            .Setup(m => m.QueryAsync(It.IsAny<GetAllRecipesQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HomeSync.Api.DTOs.Responses.PagedResult<Recipe> { Items = new List<Recipe> { recipe } });

        var pantry = new List<PantryItem> { MakePantry("ovo", 6), MakePantry("sal", 10) };
        var result = await _sut.HandleAsync(new GetRecipesByAvailableIngredientsQuery(pantry, ExactMatch: true));

        result.Should().ContainSingle(r => r.Title == "Omelete");
    }

    [Fact]
    public async Task Handle_ExactMatch_FaltaIngrediente_NaoRetornaReceita()
    {
        var recipe = MakeRecipe("Bolo", ("farinha", 200), ("leite", 300));
        _mediatorMock
            .Setup(m => m.QueryAsync(It.IsAny<GetAllRecipesQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HomeSync.Api.DTOs.Responses.PagedResult<Recipe> { Items = new List<Recipe> { recipe } });

        var pantry = new List<PantryItem> { MakePantry("farinha", 500) }; // falta leite
        var result = await _sut.HandleAsync(new GetRecipesByAvailableIngredientsQuery(pantry, ExactMatch: true));

        result.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_NaoExactMatch_PeloMenosUmIngrediente_RetornaReceita()
    {
        var recipe = MakeRecipe("Arroz", ("arroz", 200), ("alho", 10));
        _mediatorMock
            .Setup(m => m.QueryAsync(It.IsAny<GetAllRecipesQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HomeSync.Api.DTOs.Responses.PagedResult<Recipe> { Items = new List<Recipe> { recipe } });

        var pantry = new List<PantryItem> { MakePantry("arroz", 500) }; // sem alho
        var result = await _sut.HandleAsync(new GetRecipesByAvailableIngredientsQuery(pantry, ExactMatch: false));

        result.Should().ContainSingle(r => r.Title == "Arroz");
    }

    [Fact]
    public async Task Handle_NaoExactMatch_SemIngrediente_NaoRetornaReceita()
    {
        var recipe = MakeRecipe("Sopa", ("batata", 300));
        _mediatorMock
            .Setup(m => m.QueryAsync(It.IsAny<GetAllRecipesQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HomeSync.Api.DTOs.Responses.PagedResult<Recipe> { Items = new List<Recipe> { recipe } });

        var pantry = new List<PantryItem> { MakePantry("cenoura", 200) }; // ingrediente diferente
        var result = await _sut.HandleAsync(new GetRecipesByAvailableIngredientsQuery(pantry, ExactMatch: false));

        result.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_QuantidadeInsuficiente_NaoContaComoDisponivel()
    {
        var recipe = MakeRecipe("Panqueca", ("farinha", 500));
        _mediatorMock
            .Setup(m => m.QueryAsync(It.IsAny<GetAllRecipesQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HomeSync.Api.DTOs.Responses.PagedResult<Recipe> { Items = new List<Recipe> { recipe } });

        var pantry = new List<PantryItem> { MakePantry("farinha", 100) }; // menos que 500 necessário
        var result = await _sut.HandleAsync(new GetRecipesByAvailableIngredientsQuery(pantry, ExactMatch: true));

        result.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_Alternativo_DisponiveEmEstoque_ContaComoMatch()
    {
        var recipe = new Recipe
        {
            Id = "r1",
            Title = "Pão",
            Ingredients = new List<Ingredient>
            {
                new()
                {
                    Name = "manteiga",
                    Quantity = 50,
                    Alternatives = new List<AlternativeIngredient>
                    {
                        new() { Name = "margarina", Quantity = 50 }
                    }
                }
            }
        };
        _mediatorMock
            .Setup(m => m.QueryAsync(It.IsAny<GetAllRecipesQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HomeSync.Api.DTOs.Responses.PagedResult<Recipe> { Items = new List<Recipe> { recipe } });

        var pantry = new List<PantryItem> { MakePantry("margarina", 100) }; // alternativo disponível
        var result = await _sut.HandleAsync(new GetRecipesByAvailableIngredientsQuery(pantry, ExactMatch: true));

        result.Should().ContainSingle(r => r.Title == "Pão");
    }

    [Fact]
    public async Task Handle_PantryVazio_RetornaListaVazia()
    {
        var recipe = MakeRecipe("Frango", ("frango", 300));
        _mediatorMock
            .Setup(m => m.QueryAsync(It.IsAny<GetAllRecipesQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HomeSync.Api.DTOs.Responses.PagedResult<Recipe> { Items = new List<Recipe> { recipe } });

        var result = await _sut.HandleAsync(new GetRecipesByAvailableIngredientsQuery(new List<PantryItem>(), ExactMatch: false));

        result.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_MatchCaseInsensitive()
    {
        var recipe = MakeRecipe("Salada", ("alface", 100));
        _mediatorMock
            .Setup(m => m.QueryAsync(It.IsAny<GetAllRecipesQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HomeSync.Api.DTOs.Responses.PagedResult<Recipe> { Items = new List<Recipe> { recipe } });

        var pantry = new List<PantryItem> { MakePantry("ALFACE", 200) }; // pantry em maiúsculas
        var result = await _sut.HandleAsync(new GetRecipesByAvailableIngredientsQuery(pantry, ExactMatch: true));

        result.Should().ContainSingle(r => r.Title == "Salada");
    }
}
