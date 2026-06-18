using FluentAssertions;
using HomeSync.Api.DTOs.Requests;
using HomeSync.Api.Validators;

namespace HomeSync.Api.Tests.Validators;

public class ForgotPasswordRequestValidatorTests
{
    private readonly ForgotPasswordRequestValidator _sut = new();

    [Fact]
    public async Task Validate_EmailValido_DevePassar()
    {
        var request = new ForgotPasswordRequest { Email = "usuario@exemplo.com" };

        var result = await _sut.ValidateAsync(request);

        result.IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public async Task Validate_EmailVazio_DeveRetornarErroEmEmail(string? email)
    {
        var request = new ForgotPasswordRequest { Email = email! };

        var result = await _sut.ValidateAsync(request);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Email");
    }

    [Theory]
    [InlineData("nao-e-email")]
    [InlineData("@semdominio")]
    [InlineData("sem-arroba.com")]
    public async Task Validate_EmailFormatoInvalido_DeveRetornarErroEmEmail(string email)
    {
        var request = new ForgotPasswordRequest { Email = email };

        var result = await _sut.ValidateAsync(request);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Email");
    }
}
