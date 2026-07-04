using FluentAssertions;
using HomeSync.Api.DTOs.Responses;
using HomeSync.Api.Validators;

namespace HomeSync.Api.Tests.Validators;

public class PantryItemDtoValidatorTests
{
    private readonly PantryItemDtoValidator _sut = new();

    [Fact]
    public async Task Validate_ItemValido_DevePassar()
    {
        var dto = new PantryItemDto { Name = "Arroz", Quantity = 1000, Unit = "g" };

        var result = await _sut.ValidateAsync(dto);

        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public async Task Validate_ItemValidoComPreco_DevePassar()
    {
        var dto = new PantryItemDto { Name = "Leite", Quantity = 1, Unit = "L", Price = 5.99m };

        var result = await _sut.ValidateAsync(dto);

        result.IsValid.Should().BeTrue();
    }

    // Name
    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public async Task Validate_NomeVazio_DeveRetornarErroEmName(string? name)
    {
        var dto = new PantryItemDto { Name = name!, Quantity = 1, Unit = "un" };

        var result = await _sut.ValidateAsync(dto);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Name");
    }

    [Fact]
    public async Task Validate_NomeAcimaDe100Chars_DeveRetornarErroEmName()
    {
        var dto = new PantryItemDto { Name = new string('A', 101), Quantity = 1, Unit = "un" };

        var result = await _sut.ValidateAsync(dto);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Name");
    }

    [Fact]
    public async Task Validate_NomeExatamente100Chars_DevePassar()
    {
        var dto = new PantryItemDto { Name = new string('A', 100), Quantity = 1, Unit = "un" };

        var result = await _sut.ValidateAsync(dto);

        result.IsValid.Should().BeTrue();
    }

    // Quantity
    [Fact]
    public async Task Validate_QuantidadeZero_DevePassar()
    {
        var dto = new PantryItemDto { Name = "Sal", Quantity = 0, Unit = "g" };

        var result = await _sut.ValidateAsync(dto);

        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public async Task Validate_QuantidadeNegativa_DeveRetornarErroEmQuantity()
    {
        var dto = new PantryItemDto { Name = "Sal", Quantity = -1, Unit = "g" };

        var result = await _sut.ValidateAsync(dto);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Quantity");
    }

    // Unit
    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public async Task Validate_UnidadeVazia_DeveRetornarErroEmUnit(string? unit)
    {
        var dto = new PantryItemDto { Name = "Farinha", Quantity = 500, Unit = unit! };

        var result = await _sut.ValidateAsync(dto);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Unit");
    }

    // Price
    [Fact]
    public async Task Validate_PrecoZero_DevePassar()
    {
        var dto = new PantryItemDto { Name = "Água", Quantity = 1, Unit = "L", Price = 0 };

        var result = await _sut.ValidateAsync(dto);

        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public async Task Validate_PrecoNegativo_DeveRetornarErroEmPrice()
    {
        var dto = new PantryItemDto { Name = "Água", Quantity = 1, Unit = "L", Price = -0.01m };

        var result = await _sut.ValidateAsync(dto);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Price");
    }

    [Fact]
    public async Task Validate_PrecoNulo_DevePassar()
    {
        var dto = new PantryItemDto { Name = "Café", Quantity = 500, Unit = "g", Price = null };

        var result = await _sut.ValidateAsync(dto);

        result.IsValid.Should().BeTrue();
    }
}
