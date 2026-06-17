using Moq;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Memory;
using HomeSync.Api.Middleware;
using HomeSync.Api.Services;
using HomeSync.Api.Models;
using HomeSync.Api.Features.Auth;
using HomeSync.Api.Architecture.CQRS;
using Xunit;

namespace Tests.Unit.Middleware;

public class PermissionMiddlewareTests
{
    private readonly Mock<IMediatorBus> _mockMediator;
    private readonly Mock<IMemoryCache> _mockCache;
    private readonly Mock<IUserContext> _mockUserContext;
    private readonly PermissionMiddleware _middleware;

    public PermissionMiddlewareTests()
    {
        _mockMediator = new Mock<IMediatorBus>();
        _mockCache = new Mock<IMemoryCache>();
        _mockUserContext = new Mock<IUserContext>();
        _middleware = new PermissionMiddleware(_ => Task.CompletedTask);
    }

    [Fact]
    public async Task InvokeAsync_WithValidOwnedProfile_Continues()
    {
        // Arrange
        var profileId = Guid.NewGuid().ToString();
        var userId = Guid.NewGuid().ToString();
        var httpContext = CreateMockHttpContext(profileId, userId);

        var profile = new UserProfile
        {
            Id = profileId,
            OwnerId = userId  // Pertence ao usuário
        };

        _mockCache.Setup(x => x.TryGetValue(It.IsAny<object>(), out It.Ref<object>.IsAny))
            .Returns(false);
        _mockMediator.Setup(x => x.QueryAsync(It.IsAny<GetProfileByIdQuery>(), default))
            .ReturnsAsync(profile);
        _mockUserContext.Setup(x => x.UserId).Returns(userId);
        _mockUserContext.Setup(x => x.FamilyId).Returns((string)null);

        // Act
        await _middleware.InvokeAsync(httpContext, _mockMediator.Object, _mockCache.Object, _mockUserContext.Object);

        // Assert
        httpContext.Response.StatusCode.Should().Be(StatusCodes.Status200OK);
    }

    [Fact]
    public async Task InvokeAsync_WithUnownedProfile_ReturnsForbidden()
    {
        // Arrange
        var profileId = Guid.NewGuid().ToString();
        var userId = Guid.NewGuid().ToString();
        var otherUserId = Guid.NewGuid().ToString();
        var httpContext = CreateMockHttpContext(profileId, userId);

        var profile = new UserProfile
        {
            Id = profileId,
            OwnerId = otherUserId  // Pertence a outro usuário
        };

        _mockCache.Setup(x => x.TryGetValue(It.IsAny<object>(), out It.Ref<object>.IsAny))
            .Returns(false);
        _mockMediator.Setup(x => x.QueryAsync(It.IsAny<GetProfileByIdQuery>(), default))
            .ReturnsAsync(profile);
        _mockUserContext.Setup(x => x.UserId).Returns(userId);
        _mockUserContext.Setup(x => x.FamilyId).Returns((string)null);

        // Act
        await _middleware.InvokeAsync(httpContext, _mockMediator.Object, _mockCache.Object, _mockUserContext.Object);

        // Assert
        httpContext.Response.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
    }

    [Fact]
    public async Task InvokeAsync_WithLegacyNullOwnerId_Continues()
    {
        // Arrange
        var profileId = Guid.NewGuid().ToString();
        var userId = Guid.NewGuid().ToString();
        var httpContext = CreateMockHttpContext(profileId, userId);

        var profile = new UserProfile
        {
            Id = profileId,
            OwnerId = null  // Legado (dev/teste)
        };

        _mockCache.Setup(x => x.TryGetValue(It.IsAny<object>(), out It.Ref<object>.IsAny))
            .Returns(false);
        _mockMediator.Setup(x => x.QueryAsync(It.IsAny<GetProfileByIdQuery>(), default))
            .ReturnsAsync(profile);
        _mockUserContext.Setup(x => x.UserId).Returns(userId);
        _mockUserContext.Setup(x => x.FamilyId).Returns((string)null);

        // Act
        await _middleware.InvokeAsync(httpContext, _mockMediator.Object, _mockCache.Object, _mockUserContext.Object);

        // Assert
        httpContext.Response.StatusCode.Should().NotBe(StatusCodes.Status403Forbidden);
    }

    [Fact]
    public async Task InvokeAsync_WithoutActiveProfileIdHeader_Continues()
    {
        // Arrange
        var userId = Guid.NewGuid().ToString();
        var httpContext = CreateMockHttpContext(null, userId);  // Sem X-Active-Profile-Id

        _mockUserContext.Setup(x => x.UserId).Returns(userId);

        // Act
        await _middleware.InvokeAsync(httpContext, _mockMediator.Object, _mockCache.Object, _mockUserContext.Object);

        // Assert
        _mockMediator.Verify(x => x.QueryAsync(It.IsAny<GetProfileByIdQuery>(), default), Times.Never);
    }

    [Fact]
    public async Task InvokeAsync_WithCachedProfile_SkipsRepository()
    {
        // Arrange
        var profileId = Guid.NewGuid().ToString();
        var userId = Guid.NewGuid().ToString();
        var httpContext = CreateMockHttpContext(profileId, userId);

        object cachedOwnerId = userId;
        _mockCache.Setup(x => x.TryGetValue(It.IsAny<object>(), out cachedOwnerId))
            .Returns(true);
        _mockUserContext.Setup(x => x.UserId).Returns(userId);
        _mockUserContext.Setup(x => x.FamilyId).Returns((string)null);

        // Act
        await _middleware.InvokeAsync(httpContext, _mockMediator.Object, _mockCache.Object, _mockUserContext.Object);

        // Assert
        _mockMediator.Verify(x => x.QueryAsync(It.IsAny<GetProfileByIdQuery>(), default), Times.Never);
    }

    private HttpContext CreateMockHttpContext(string? profileId, string userId)
    {
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Path = "/api/v1/pantry";
        httpContext.Request.Headers["X-User-Id"] = userId;

        if (!string.IsNullOrEmpty(profileId))
        {
            httpContext.Request.Headers["X-Active-Profile-Id"] = profileId;
        }

        return httpContext;
    }
}
