using FluentAssertions;
using HomeSync.Api.DTOs.Requests;
using HomeSync.Api.Validators;
using Xunit;

namespace HomeSync.Api.Tests.Validators;

public class JoinFamilyRequestValidatorTests
{
    private readonly JoinFamilyRequestValidator _sut = new();

    [Fact]
    public async Task Validate_CodigoValido_DevePassar()
    {
        var result = await _sut.ValidateAsync(new JoinFamilyRequest { FamilyCode = "ABC123" });

        result.IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public async Task Validate_CodigoVazio_DeveRetornarErro(string? code)
    {
        var result = await _sut.ValidateAsync(new JoinFamilyRequest { FamilyCode = code! });

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "FamilyCode");
    }

    [Theory]
    [InlineData("AB12")]    // 4 chars — curto demais
    [InlineData("ABCDE")]   // 5 chars
    [InlineData("ABCDE12")] // 7 chars — longo demais
    public async Task Validate_CodigoComTamanhoErrado_DeveRetornarErro(string code)
    {
        var result = await _sut.ValidateAsync(new JoinFamilyRequest { FamilyCode = code });

        result.IsValid.Should().BeFalse();
        result.Errors
            .Should().Contain(e => e.PropertyName == "FamilyCode")
            .Which.ErrorMessage.Should().Contain("error.validation.exactLength");
    }

    [Fact]
    public async Task Validate_CodigoComExatamente6Chars_DevePassar()
    {
        var result = await _sut.ValidateAsync(new JoinFamilyRequest { FamilyCode = "XY1234" });

        result.IsValid.Should().BeTrue();
    }
}
