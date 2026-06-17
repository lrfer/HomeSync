using FluentAssertions;
using HomeSync.Api.DTOs.Requests;
using HomeSync.Api.Validators;
using Xunit;

namespace HomeSync.Api.Tests.Validators;

public class LoginRequestValidatorTests
{
    private readonly LoginRequestValidator _sut = new();

    [Fact]
    public async Task Validate_CredenciaisValidas_DevePassar()
    {
        var result = await _sut.ValidateAsync(new LoginRequest
        {
            Email = "usuario@example.com",
            Password = "Senha123!"
        });

        result.IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("   ")]
    public async Task Validate_EmailVazio_DeveRetornarErro(string? email)
    {
        var result = await _sut.ValidateAsync(new LoginRequest
        {
            Email = email!,
            Password = "Senha123!"
        });

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Email");
    }

    [Theory]
    [InlineData("nao-e-email")]
    [InlineData("semdominio@")]
    [InlineData("@semusuario.com")]
    public async Task Validate_EmailFormatoInvalido_DeveRetornarErro(string email)
    {
        var result = await _sut.ValidateAsync(new LoginRequest
        {
            Email = email,
            Password = "Senha123!"
        });

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Email");
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public async Task Validate_SenhaVazia_DeveRetornarErro(string? password)
    {
        var result = await _sut.ValidateAsync(new LoginRequest
        {
            Email = "usuario@example.com",
            Password = password!
        });

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Password");
    }

    [Fact]
    public async Task Validate_MultiplosErros_DeveRetornarTodos()
    {
        var result = await _sut.ValidateAsync(new LoginRequest
        {
            Email = "invalido",
            Password = null!
        });

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Email");
        result.Errors.Should().Contain(e => e.PropertyName == "Password");
    }
}
