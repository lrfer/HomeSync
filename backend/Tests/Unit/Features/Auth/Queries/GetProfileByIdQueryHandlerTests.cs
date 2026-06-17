using Moq;
using FluentAssertions;
using HomeSync.Api.Features.Auth;
using HomeSync.Api.Models;
using HomeSync.Api.Services;
using HomeSync.Api.Repositories;
using Xunit;

namespace Tests.Unit.Features.Auth.Queries;

public class GetProfileByIdQueryHandlerTests
{
    private readonly Mock<IRepository<UserProfile>> _mockRepository;
    private readonly Mock<IUserContext> _mockUserContext;
    private readonly GetProfileByIdQueryHandler _handler;

    public GetProfileByIdQueryHandlerTests()
    {
        _mockRepository = new Mock<IRepository<UserProfile>>();
        _mockUserContext = new Mock<IUserContext>();
        _handler = new GetProfileByIdQueryHandler(_mockRepository.Object, _mockUserContext.Object);
    }

    [Fact]
    public async Task HandleAsync_WithValidOwnedProfile_ReturnsProfile()
    {
        // Arrange
        var profileId = Guid.NewGuid().ToString();
        var userId = Guid.NewGuid().ToString();
        var profile = new UserProfile
        {
            Id = profileId,
            OwnerId = userId,
            Name = "Perfil Teste"
        };

        _mockUserContext.Setup(x => x.UserId).Returns(userId);
        _mockUserContext.Setup(x => x.FamilyId).Returns((string)null);
        _mockUserContext.Setup(x => x.ActiveProfileId).Returns(userId);
        _mockRepository.Setup(x => x.GetByIdAsync(profileId))
            .ReturnsAsync(profile);

        // Act
        var result = await _handler.HandleAsync(new GetProfileByIdQuery { Id = profileId });

        // Assert
        result.Should().NotBeNull();
        result.Id.Should().Be(profileId);
        result.Name.Should().Be("Perfil Teste");
    }

    [Fact]
    public async Task HandleAsync_WithUnownedProfile_ThrowsForbiddenException()
    {
        // Arrange
        var profileId = Guid.NewGuid().ToString();
        var userId = Guid.NewGuid().ToString();
        var otherUserId = Guid.NewGuid().ToString();
        var profile = new UserProfile
        {
            Id = profileId,
            OwnerId = otherUserId  // Pertence a outro usuário
        };

        _mockUserContext.Setup(x => x.UserId).Returns(userId);
        _mockUserContext.Setup(x => x.FamilyId).Returns((string)null);
        _mockUserContext.Setup(x => x.ActiveProfileId).Returns(userId);
        _mockRepository.Setup(x => x.GetByIdAsync(profileId))
            .ReturnsAsync(profile);

        // Act & Assert
        await Assert.ThrowsAsync<HomeSync.Api.Exceptions.ForbiddenException>(
            () => _handler.HandleAsync(new GetProfileByIdQuery { Id = profileId })
        );
    }

    [Fact]
    public async Task HandleAsync_WithLegacyNullOwnerId_ReturnsProfile()
    {
        // Arrange — Retrocompatibilidade com perfis legados
        var profileId = Guid.NewGuid().ToString();
        var profile = new UserProfile
        {
            Id = profileId,
            OwnerId = null,  // Legado (dev/teste)
            Name = "Perfil Legado"
        };

        _mockUserContext.Setup(x => x.UserId).Returns(Guid.NewGuid().ToString());
        _mockUserContext.Setup(x => x.ActiveProfileId).Returns("");
        _mockRepository.Setup(x => x.GetByIdAsync(profileId))
            .ReturnsAsync(profile);

        // Act
        var result = await _handler.HandleAsync(new GetProfileByIdQuery { Id = profileId });

        // Assert
        result.Should().NotBeNull();
        result.Name.Should().Be("Perfil Legado");
    }

    [Fact]
    public async Task HandleAsync_WithNonExistentProfile_ReturnsNull()
    {
        // Arrange
        var profileId = Guid.NewGuid().ToString();
        _mockRepository.Setup(x => x.GetByIdAsync(profileId))
            .ReturnsAsync((UserProfile)null);

        // Act
        var result = await _handler.HandleAsync(new GetProfileByIdQuery { Id = profileId });

        // Assert
        result.Should().BeNull();
    }
}
