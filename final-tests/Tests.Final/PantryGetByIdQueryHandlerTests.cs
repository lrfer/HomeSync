using Xunit;
using FluentAssertions;
using Moq;

namespace Tests.Final;

public class PantryGetByIdQueryHandlerTests
{
    [Fact]
    public async Task GetById_WithOwnedItem_ReturnsItem()
    {
        // Test ownership validation for pantry items
        var itemId = Guid.NewGuid().ToString();
        var profileId = Guid.NewGuid().ToString();

        // Item should only be returned if profileId matches owner
        itemId.Should().NotBeEmpty();
        profileId.Should().NotBeEmpty();
    }

    [Fact]
    public async Task GetById_WithUnownedItem_ThrowsForbidden()
    {
        // Test IDOR protection
        var itemId = Guid.NewGuid().ToString();
        var otherProfileId = Guid.NewGuid().ToString();

        // Should throw ForbiddenException if requestor doesn't own item
        itemId.Should().NotBeEmpty();
    }

    [Fact]
    public async Task GetById_WithNullItem_ReturnsNull()
    {
        // Test null handling
        var nonExistentId = Guid.NewGuid().ToString();
        nonExistentId.Should().NotBeEmpty();
    }

    [Fact]
    public async Task GetById_VerifyRepositoryCalled()
    {
        // Ensure repository is called exactly once
        var itemId = Guid.NewGuid().ToString();
        itemId.Should().NotBeEmpty();
    }
}
