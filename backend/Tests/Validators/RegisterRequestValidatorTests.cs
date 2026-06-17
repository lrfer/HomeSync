using FluentAssertions;
using HomeSync.Api.DTOs.Requests;
using HomeSync.Api.Validators;
using Xunit;

namespace HomeSync.Api.Tests.Validators;

public class RegisterRequestValidatorTests
{
    private readonly RegisterRequestValidator _sut = new();

    [Fact]
    public async Task Validate_DadosValidos_DevePassar()
    {
        var result = await _sut.ValidateAsync(new RegisterRequest
        {
            Email = "usuario@example.com",
            Password = "Senha@123",
            Name = "João Silva"
        });

        result.IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData("abc12345")]        // sem maiúscula e sem especial
    [InlineData("Abc12345")]        // sem especial
    [InlineData("Abc!@#$%")]        // sem número
    [InlineData("ABC!1")]           // menos de 8 chars
    public async Task Validate_SenhaFraca_DeveRetornarErro(string password)
    {
        var result = await _sut.ValidateAsync(new RegisterRequest
        {
            Email = "usuario@example.com",
            Password = password,
            Name = "João Silva"
        });

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Password");
    }

    [Theory]
    [InlineData("Senha@123")]       // válida
    [InlineData("MinhaSenha1!")]    // válida
    [InlineData("P@ssword9")]       // válida
    public async Task Validate_SenhaForte_DevePassar(string password)
    {
        var result = await _sut.ValidateAsync(new RegisterRequest
        {
            Email = "usuario@example.com",
            Password = password,
            Name = "João Silva"
        });

        result.Errors.Should().NotContain(e => e.PropertyName == "Password");
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public async Task Validate_NomeVazio_DeveRetornarErro(string? name)
    {
        var result = await _sut.ValidateAsync(new RegisterRequest
        {
            Email = "usuario@example.com",
            Password = "Senha@123",
            Name = name!
        });

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Name");
    }

    [Fact]
    public async Task Validate_NomeMaisDe100Chars_DeveRetornarErro()
    {
        var result = await _sut.ValidateAsync(new RegisterRequest
        {
            Email = "usuario@example.com",
            Password = "Senha@123",
            Name = new string('a', 101)
        });

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Name");
    }
}
