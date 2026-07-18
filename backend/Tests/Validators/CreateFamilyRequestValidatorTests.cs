using FluentAssertions;
using HomeSync.Api.DTOs.Requests;
using HomeSync.Api.Validators;
using Xunit;

namespace HomeSync.Api.Tests.Validators;

public class CreateFamilyRequestValidatorTests
{
    private readonly CreateFamilyRequestValidator _sut = new();

    [Fact]
    public async Task Validate_NomeValido_DevePassar()
    {
        var result = await _sut.ValidateAsync(new CreateFamilyRequest { Name = "Família Silva" });

        result.IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("   ")]
    public async Task Validate_NomeVazio_DeveRetornarErro(string? name)
    {
        var result = await _sut.ValidateAsync(new CreateFamilyRequest { Name = name! });

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Name");
    }

    [Fact]
    public async Task Validate_NomeMaisDe100Chars_DeveRetornarErro()
    {
        var result = await _sut.ValidateAsync(new CreateFamilyRequest
        {
            Name = new string('a', 101)
        });

        result.IsValid.Should().BeFalse();
        result.Errors
            .Should().ContainSingle(e => e.PropertyName == "Name")
            .Which.ErrorMessage.Should().Contain("error.validation.maxLength");
    }

    [Fact]
    public async Task Validate_NomeExatamente100Chars_DevePassar()
    {
        var result = await _sut.ValidateAsync(new CreateFamilyRequest
        {
            Name = new string('a', 100)
        });

        result.IsValid.Should().BeTrue();
    }
}
