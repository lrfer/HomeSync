using Moq;
using FluentAssertions;
using HomeSync.Api.Features.Auth;
using HomeSync.Api.Models;
using HomeSync.Api.Services;
using HomeSync.Api.Repositories;
using Xunit;

namespace Tests.Unit.Features.Auth.Commands;

public class CreateProfileCommandHandlerTests
{
    private readonly Mock<IRepository<UserProfile>> _mockRepository;
    private readonly Mock<IUserContext> _mockUserContext;
    private readonly CreateProfileCommandHandler _handler;

    public CreateProfileCommandHandlerTests()
    {
        _mockRepository = new Mock<IRepository<UserProfile>>();
        _mockUserContext = new Mock<IUserContext>();
        _handler = new CreateProfileCommandHandler(_mockRepository.Object, _mockUserContext.Object);
    }

    [Fact]
    public async Task HandleAsync_WithValidProfile_SetsOwnerId()
    {
        // Arrange
        var userId = Guid.NewGuid().ToString();
        var profile = new UserProfile
        {
            Id = Guid.NewGuid().ToString(),
            Name = "Novo Perfil",
            OwnerId = null  // Antes não tinha OwnerId
        };

        _mockUserContext.Setup(x => x.FamilyId).Returns((string)null);
        _mockUserContext.Setup(x => x.UserId).Returns(userId);
        _mockRepository.Setup(x => x.CreateAsync(It.IsAny<UserProfile>()))
            .Returns(Task.CompletedTask);

        // Act
        var result = await _handler.HandleAsync(new CreateProfileCommand { Profile = profile });

        // Assert
        result.OwnerId.Should().Be(userId);
        result.Name.Should().Be("Novo Perfil");
    }

    [Fact]
    public async Task HandleAsync_WithFamilyId_SetsFamilyIdAsOwnerId()
    {
        // Arrange
        var userId = Guid.NewGuid().ToString();
        var familyId = Guid.NewGuid().ToString();
        var profile = new UserProfile
        {
            Id = Guid.NewGuid().ToString(),
            Name = "Perfil Familiar",
            OwnerId = null
        };

        _mockUserContext.Setup(x => x.FamilyId).Returns(familyId);
        _mockUserContext.Setup(x => x.UserId).Returns(userId);
        _mockRepository.Setup(x => x.CreateAsync(It.IsAny<UserProfile>()))
            .Returns(Task.CompletedTask);

        // Act
        var result = await _handler.HandleAsync(new CreateProfileCommand { Profile = profile });

        // Assert
        result.OwnerId.Should().Be(familyId);  // FamilyId tem prioridade
    }

    [Fact]
    public async Task HandleAsync_CreatedAtIsSetToUtcNow()
    {
        // Arrange
        var userId = Guid.NewGuid().ToString();
        var beforeTime = DateTime.UtcNow;
        var profile = new UserProfile
        {
            Id = Guid.NewGuid().ToString(),
            Name = "Perfil com Data",
            CreatedAt = DateTime.MinValue
        };

        _mockUserContext.Setup(x => x.FamilyId).Returns((string)null);
        _mockUserContext.Setup(x => x.UserId).Returns(userId);
        _mockRepository.Setup(x => x.CreateAsync(It.IsAny<UserProfile>()))
            .Returns(Task.CompletedTask);

        // Act
        var result = await _handler.HandleAsync(new CreateProfileCommand { Profile = profile });
        var afterTime = DateTime.UtcNow;

        // Assert
        result.CreatedAt.Should().BeGreaterThanOrEqualTo(beforeTime);
        result.CreatedAt.Should().BeLessThanOrEqualTo(afterTime);
    }

    [Fact]
    public async Task HandleAsync_CallsRepositoryCreateAsync()
    {
        // Arrange
        var userId = Guid.NewGuid().ToString();
        var profile = new UserProfile
        {
            Id = Guid.NewGuid().ToString(),
            Name = "Perfil para Repositório"
        };

        _mockUserContext.Setup(x => x.FamilyId).Returns((string)null);
        _mockUserContext.Setup(x => x.UserId).Returns(userId);
        _mockRepository.Setup(x => x.CreateAsync(It.IsAny<UserProfile>()))
            .Returns(Task.CompletedTask);

        // Act
        await _handler.HandleAsync(new CreateProfileCommand { Profile = profile });

        // Assert
        _mockRepository.Verify(x => x.CreateAsync(It.IsAny<UserProfile>()), Times.Once);
    }
}
