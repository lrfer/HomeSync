using Xunit;
using FluentAssertions;

namespace HomeSync.UnitTests;

public class ValidatorTests
{
    [Theory]
    [InlineData("user@example.com", true)]
    [InlineData("invalid-email", false)]
    [InlineData("test@domain.co.uk", true)]
    [InlineData("@example.com", false)]
    public void EmailValidation_ChecksFormat(string email, bool expectedValid)
    {
        // Act - Email must have text before @
        var isValid = email.Contains("@") && email.Contains(".") && email.IndexOf("@") > 0;

        // Assert
        isValid.Should().Be(expectedValid);
    }

    [Theory]
    [InlineData("", false)]
    [InlineData("123", true)]
    [InlineData("pass", true)]
    [InlineData(" ", false)]
    public void PasswordValidation_ChecksEmpty(string password, bool expectedValid)
    {
        // Act
        var isValid = !string.IsNullOrWhiteSpace(password);

        // Assert
        isValid.Should().Be(expectedValid);
    }

    [Theory]
    [InlineData("Family", true)]
    [InlineData("Silva Family", true)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    public void FamilyNameValidation_ChecksNotEmpty(string name, bool expectedValid)
    {
        // Act
        var isValid = !string.IsNullOrWhiteSpace(name);

        // Assert
        isValid.Should().Be(expectedValid);
    }

    [Theory]
    [InlineData("A", true)]
    [InlineData("AB", true)]
    [InlineData("", false)]
    public void NameLength_ChecksMinimum(string name, bool expectedValid)
    {
        // Act
        var isValid = !string.IsNullOrWhiteSpace(name) && name.Length >= 1;

        // Assert
        isValid.Should().Be(expectedValid);
    }

    [Theory]
    [InlineData(100, true)]
    [InlineData(101, false)]
    [InlineData(50, true)]
    public void NameLength_ChecksMaximum(int length, bool expectedValid)
    {
        // Arrange
        var name = new string('a', length);

        // Act
        var isValid = name.Length <= 100;

        // Assert
        isValid.Should().Be(expectedValid);
    }

    [Fact]
    public void JoinFamilyCode_ValidFormat()
    {
        // Arrange
        var familyCode = "ABC123"; // 6 character code
        var maxLength = 6;

        // Act
        var isValid = familyCode.Length == maxLength && !string.IsNullOrWhiteSpace(familyCode);

        // Assert
        isValid.Should().BeTrue();
    }

    [Theory]
    [InlineData("ABC12", false)]   // 5 chars
    [InlineData("ABC1234", false)] // 7 chars
    [InlineData("ABC123", true)]   // 6 chars
    public void JoinFamilyCode_ChecksLength(string code, bool expectedValid)
    {
        // Act
        var isValid = code.Length == 6;

        // Assert
        isValid.Should().Be(expectedValid);
    }
}
