using FluentAssertions;
using HomeSync.Api.DTOs.Responses;
using HomeSync.Api.Validators;

namespace HomeSync.Api.Tests.Validators;

public class ShoppingItemDtoValidatorTests
{
    private readonly ShoppingItemDtoValidator _sut = new();

    [Fact]
    public async Task Validate_ItemValido_DevePassar()
    {
        var dto = new ShoppingItemDto { Name = "Pão", Quantity = 2, Unit = "un" };

        var result = await _sut.ValidateAsync(dto);

        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public async Task Validate_ItemValidoComPreco_DevePassar()
    {
        var dto = new ShoppingItemDto { Name = "Iogurte", Quantity = 1, Unit = "un", Price = 3.50m };

        var result = await _sut.ValidateAsync(dto);

        result.IsValid.Should().BeTrue();
    }

    // Name
    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public async Task Validate_NomeVazio_DeveRetornarErroEmName(string? name)
    {
        var dto = new ShoppingItemDto { Name = name!, Quantity = 1, Unit = "un" };

        var result = await _sut.ValidateAsync(dto);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Name");
    }

    [Fact]
    public async Task Validate_NomeAcimaDe100Chars_DeveRetornarErroEmName()
    {
        var dto = new ShoppingItemDto { Name = new string('X', 101), Quantity = 1, Unit = "un" };

        var result = await _sut.ValidateAsync(dto);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Name");
    }

    [Fact]
    public async Task Validate_NomeExatamente100Chars_DevePassar()
    {
        var dto = new ShoppingItemDto { Name = new string('X', 100), Quantity = 1, Unit = "un" };

        var result = await _sut.ValidateAsync(dto);

        result.IsValid.Should().BeTrue();
    }

    // Quantity — Shopping exige > 0, diferente de Pantry que aceita >= 0
    [Fact]
    public async Task Validate_QuantidadeZero_DeveRetornarErroEmQuantity()
    {
        var dto = new ShoppingItemDto { Name = "Leite", Quantity = 0, Unit = "L" };

        var result = await _sut.ValidateAsync(dto);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Quantity");
    }

    [Fact]
    public async Task Validate_QuantidadeNegativa_DeveRetornarErroEmQuantity()
    {
        var dto = new ShoppingItemDto { Name = "Leite", Quantity = -1, Unit = "L" };

        var result = await _sut.ValidateAsync(dto);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Quantity");
    }

    [Fact]
    public async Task Validate_QuantidadePositiva_DevePassar()
    {
        var dto = new ShoppingItemDto { Name = "Leite", Quantity = 0.5, Unit = "L" };

        var result = await _sut.ValidateAsync(dto);

        result.IsValid.Should().BeTrue();
    }

    // Unit
    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public async Task Validate_UnidadeVazia_DeveRetornarErroEmUnit(string? unit)
    {
        var dto = new ShoppingItemDto { Name = "Café", Quantity = 1, Unit = unit! };

        var result = await _sut.ValidateAsync(dto);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Unit");
    }

    // Price
    [Fact]
    public async Task Validate_PrecoZero_DevePassar()
    {
        var dto = new ShoppingItemDto { Name = "Água", Quantity = 1, Unit = "L", Price = 0 };

        var result = await _sut.ValidateAsync(dto);

        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public async Task Validate_PrecoNegativo_DeveRetornarErroEmPrice()
    {
        var dto = new ShoppingItemDto { Name = "Água", Quantity = 1, Unit = "L", Price = -1 };

        var result = await _sut.ValidateAsync(dto);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Price");
    }

    [Fact]
    public async Task Validate_PrecoNulo_DevePassar()
    {
        var dto = new ShoppingItemDto { Name = "Maçã", Quantity = 3, Unit = "un", Price = null };

        var result = await _sut.ValidateAsync(dto);

        result.IsValid.Should().BeTrue();
    }
}
