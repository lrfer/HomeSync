using FluentAssertions;
using HomeSync.Api.Controllers;
using HomeSync.Api.DTOs.Responses;
using HomeSync.Api.Features.Recipes;
using HomeSync.Api.Models;
using HomeSync.Api.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Moq;

namespace HomeSync.Api.Tests.Controllers;

public class RecipesControllerTests : ControllerTestBase
{
    private readonly Mock<IUserContext> _userContextMock = new();
    private readonly RecipesController _sut;

    public RecipesControllerTests()
    {
        var optionsMock = new Mock<IOptions<UnitConverterService.DensityConfig>>();
        optionsMock.Setup(o => o.Value).Returns(new UnitConverterService.DensityConfig());
        var unitConverter = new UnitConverterService(optionsMock.Object);

        var calculatorMock = new Mock<HomeSync.Api.Features.Recipes.Services.IRecipeAvailabilityCalculator>();

        _sut = new RecipesController(
            HubContextMock.Object,
            unitConverter,
            _userContextMock.Object,
            calculatorMock.Object);

        // RecipesController usa Mediator e Mapper via HttpContext.RequestServices
        SetupControllerContext(_sut);
    }

    // ──── GetAll ────

    [Fact]
    public async Task GetAll_RetornaListaMapeada_Retorna200()
    {
        var recipes = new List<Recipe>
        {
            new() { Id = "r1", Title = "Bolo de cenoura" },
            new() { Id = "r2", Title = "Frango grelhado" }
        };
        var pagedResult = new HomeSync.Api.DTOs.Responses.PagedResult<Recipe>
        {
            Items = recipes,
            CurrentPage = 1,
            PageSize = 12,
            TotalItems = 2,
            TotalPages = 1
        };
        MediatorMock.Setup(m => m.QueryAsync(It.IsAny<GetAllRecipesQuery>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync(pagedResult);

        var result = await _sut.GetAll();

        var ok = result.Result.Should().BeOfType<OkObjectResult>().Subject;
        var pagedDto = ok.Value.Should().BeOfType<HomeSync.Api.DTOs.Responses.PagedResult<RecipeDto>>().Subject;
        pagedDto.Items.Should().HaveCount(2);
        pagedDto.Items[0].Title.Should().Be("Bolo de cenoura");
    }

    // ──── GetById ────

    [Fact]
    public async Task GetById_ReceitaEncontrada_Retorna200()
    {
        var recipe = new Recipe { Id = "r1", Title = "Lasanha" };
        MediatorMock.Setup(m => m.QueryAsync(It.IsAny<GetRecipeByIdQuery>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync(recipe);

        var result = await _sut.GetById("r1");

        var ok = result.Result.Should().BeOfType<OkObjectResult>().Subject;
        ok.Value.Should().BeOfType<RecipeDto>().Which.Title.Should().Be("Lasanha");
    }

    [Fact]
    public async Task GetById_ReceitaNaoEncontrada_LancaNotFoundException()
    {
        MediatorMock.Setup(m => m.QueryAsync(It.IsAny<GetRecipeByIdQuery>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync((Recipe?)null);

        var act = async () => await _sut.GetById("nao-existe");

        await act.Should().ThrowAsync<Exceptions.NotFoundException>();
    }

    // ──── Create ────

    [Fact]
    public async Task Create_ReceitaValida_Retorna201()
    {
        var created = new Recipe { Id = "nova-1", Title = "Sopa de legumes" };
        MediatorMock.Setup(m => m.SendAsync(It.IsAny<CreateRecipeCommand>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync(created);

        var result = await _sut.Create(new RecipeDto { Title = "Sopa de legumes" });

        var createdAt = result.Result.Should().BeOfType<CreatedAtActionResult>().Subject;
        createdAt.StatusCode.Should().Be(201);
        createdAt.Value.Should().BeOfType<RecipeDto>().Which.Title.Should().Be("Sopa de legumes");
    }

    // ──── Update ────

    [Fact]
    public async Task Update_ReceitaEncontrada_Retorna204()
    {
        var existing = new Recipe { Id = "r1", Title = "Frango" };
        MediatorMock.Setup(m => m.QueryAsync(It.IsAny<GetRecipeByIdQuery>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync(existing);
        MediatorMock.Setup(m => m.SendAsync(It.IsAny<UpdateRecipeCommand>(), It.IsAny<CancellationToken>()))
                    .Returns(Task.CompletedTask);

        var result = await _sut.Update("r1", new RecipeDto { Title = "Frango ao molho" });

        result.Should().BeOfType<NoContentResult>();
    }

    [Fact]
    public async Task Update_ReceitaNaoEncontrada_LancaNotFoundException()
    {
        MediatorMock.Setup(m => m.QueryAsync(It.IsAny<GetRecipeByIdQuery>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync((Recipe?)null);

        var act = async () => await _sut.Update("nao-existe", new RecipeDto());

        await act.Should().ThrowAsync<Exceptions.NotFoundException>();
    }

    // ──── Delete ────

    [Fact]
    public async Task Delete_ReceitaEncontrada_Retorna204()
    {
        var existing = new Recipe { Id = "r1", Title = "Frango" };
        MediatorMock.Setup(m => m.QueryAsync(It.IsAny<GetRecipeByIdQuery>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync(existing);
        MediatorMock.Setup(m => m.SendAsync(It.IsAny<DeleteRecipeCommand>(), It.IsAny<CancellationToken>()))
                    .Returns(Task.CompletedTask);

        var result = await _sut.Delete("r1");

        result.Should().BeOfType<NoContentResult>();
    }

    [Fact]
    public async Task Delete_ReceitaNaoEncontrada_LancaNotFoundException()
    {
        MediatorMock.Setup(m => m.QueryAsync(It.IsAny<GetRecipeByIdQuery>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync((Recipe?)null);

        var act = async () => await _sut.Delete("nao-existe");

        await act.Should().ThrowAsync<Exceptions.NotFoundException>();
    }
}
