using FluentAssertions;
using HomeSync.Api.DTOs.Responses;
using HomeSync.Api.Models;
using HomeSync.Api.Validators;

namespace HomeSync.Api.Tests.Validators;

public class RecipeDtoValidatorTests
{
    private readonly RecipeDtoValidator _sut = new();

    private static RecipeDto ReceitaValida() => new()
    {
        Title = "Bolo de Cenoura",
        PrepTime = 45,
        Servings = 8,
        Ingredients = [new Ingredient { Name = "cenoura", Quantity = 200, Unit = "g" }]
    };

    [Fact]
    public async Task Validate_ReceitaValida_DevePassar()
    {
        var result = await _sut.ValidateAsync(ReceitaValida());

        result.IsValid.Should().BeTrue();
    }

    // Title
    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public async Task Validate_TituloVazio_DeveRetornarErroEmTitle(string? title)
    {
        var dto = ReceitaValida();
        dto.Title = title!;

        var result = await _sut.ValidateAsync(dto);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Title");
    }

    [Fact]
    public async Task Validate_TituloAcimaDe150Chars_DeveRetornarErroEmTitle()
    {
        var dto = ReceitaValida();
        dto.Title = new string('T', 151);

        var result = await _sut.ValidateAsync(dto);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Title");
    }

    [Fact]
    public async Task Validate_TituloExatamente150Chars_DevePassar()
    {
        var dto = ReceitaValida();
        dto.Title = new string('T', 150);

        var result = await _sut.ValidateAsync(dto);

        result.IsValid.Should().BeTrue();
    }

    // PrepTime
    [Fact]
    public async Task Validate_PrepTimeZero_DeveRetornarErroEmPrepTime()
    {
        var dto = ReceitaValida();
        dto.PrepTime = 0;

        var result = await _sut.ValidateAsync(dto);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "PrepTime");
    }

    [Fact]
    public async Task Validate_PrepTimeNegativo_DeveRetornarErroEmPrepTime()
    {
        var dto = ReceitaValida();
        dto.PrepTime = -10;

        var result = await _sut.ValidateAsync(dto);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "PrepTime");
    }

    [Fact]
    public async Task Validate_PrepTimeUm_DevePassar()
    {
        var dto = ReceitaValida();
        dto.PrepTime = 1;

        var result = await _sut.ValidateAsync(dto);

        result.IsValid.Should().BeTrue();
    }

    // Servings
    [Fact]
    public async Task Validate_ServingsZero_DeveRetornarErroEmServings()
    {
        var dto = ReceitaValida();
        dto.Servings = 0;

        var result = await _sut.ValidateAsync(dto);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Servings");
    }

    [Fact]
    public async Task Validate_ServingsUm_DevePassar()
    {
        var dto = ReceitaValida();
        dto.Servings = 1;

        var result = await _sut.ValidateAsync(dto);

        result.IsValid.Should().BeTrue();
    }

    // Ingredients
    [Fact]
    public async Task Validate_IngredientesVazios_DeveRetornarErroEmIngredients()
    {
        var dto = ReceitaValida();
        dto.Ingredients = [];

        var result = await _sut.ValidateAsync(dto);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Ingredients");
    }

    [Fact]
    public async Task Validate_MultiplosErros_DeveRetornarTodos()
    {
        var dto = new RecipeDto
        {
            Title = "",
            PrepTime = 0,
            Servings = 0,
            Ingredients = []
        };

        var result = await _sut.ValidateAsync(dto);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Title");
        result.Errors.Should().Contain(e => e.PropertyName == "PrepTime");
        result.Errors.Should().Contain(e => e.PropertyName == "Servings");
        result.Errors.Should().Contain(e => e.PropertyName == "Ingredients");
    }
}
