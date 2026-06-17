using FluentAssertions;
using HomeSync.Api.Validators;
using HomeSync.Api.DTOs.Requests;
using Xunit;

namespace Tests.Unit.Validators;

public class CreateFamilyRequestValidatorTests
{
    private readonly CreateFamilyRequestValidator _validator;

    public CreateFamilyRequestValidatorTests()
    {
        _validator = new CreateFamilyRequestValidator();
    }

    [Fact]
    public async Task Validate_WithValidName_ShouldPass()
    {
        // Arrange
        var request = new CreateFamilyRequest { Name = "Família Silva" };

        // Act
        var result = await _validator.ValidateAsync(request);

        // Assert
        result.IsValid.Should().BeTrue();
        result.Errors.Should().BeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public async Task Validate_WithEmptyName_ShouldFail(string name)
    {
        // Arrange
        var request = new CreateFamilyRequest { Name = name };

        // Act
        var result = await _validator.ValidateAsync(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Name");
    }

    [Fact]
    public async Task Validate_WithNameExceedingMaxLength_ShouldFail()
    {
        // Arrange
        var request = new CreateFamilyRequest
        {
            Name = new string('a', 101)  // 101 caracteres (máx é 100)
        };

        // Act
        var result = await _validator.ValidateAsync(request);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Name");
    }

    [Fact]
    public async Task Validate_WithMaximumLength_ShouldPass()
    {
        // Arrange
        var request = new CreateFamilyRequest
        {
            Name = new string('a', 100)  // Exatamente 100 caracteres
        };

        // Act
        var result = await _validator.ValidateAsync(request);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData("F")]
    [InlineData("Família")]
    [InlineData("Minha Família 2025")]
    [InlineData("A B C D E F G H I J K")]
    public async Task Validate_WithValidNames_ShouldPass(string name)
    {
        // Arrange
        var request = new CreateFamilyRequest { Name = name };

        // Act
        var result = await _validator.ValidateAsync(request);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public async Task Validate_WithWhitespaceOnly_ShouldFail()
    {
        // Arrange
        var request = new CreateFamilyRequest { Name = "   " };

        // Act
        var result = await _validator.ValidateAsync(request);

        // Assert
        result.IsValid.Should().BeFalse();
    }
}
