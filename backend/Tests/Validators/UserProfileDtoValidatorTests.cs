using FluentAssertions;
using HomeSync.Api.DTOs.Responses;
using HomeSync.Api.Validators;

namespace HomeSync.Api.Tests.Validators;

public class UserProfileDtoValidatorTests
{
    private readonly UserProfileDtoValidator _sut = new();

    [Fact]
    public async Task Validate_DtoValido_DevePassar()
    {
        var dto = new UserProfileDto { Name = "João" };

        var result = await _sut.ValidateAsync(dto);

        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public async Task Validate_NomeExatamente50Chars_DevePassar()
    {
        var dto = new UserProfileDto { Name = new string('A', 50) };

        var result = await _sut.ValidateAsync(dto);

        result.IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public async Task Validate_NomeVazio_DeveRetornarErroEmName(string? name)
    {
        var dto = new UserProfileDto { Name = name! };

        var result = await _sut.ValidateAsync(dto);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Name");
    }

    [Fact]
    public async Task Validate_NomeAcimaDe50Chars_DeveRetornarErroEmName()
    {
        var dto = new UserProfileDto { Name = new string('X', 51) };

        var result = await _sut.ValidateAsync(dto);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Name");
    }

    [Fact]
    public async Task Validate_DtoComAvatarEPin_DevePassar()
    {
        var dto = new UserProfileDto
        {
            Name = "Maria",
            AvatarUrl = "https://example.com/avatar.png",
            ReadOnlyPin = "1234"
        };

        var result = await _sut.ValidateAsync(dto);

        result.IsValid.Should().BeTrue();
    }
}
