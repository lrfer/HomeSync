using HomeSync.Api.Features.Auth.Commands;
using FluentAssertions;
using HomeSync.Api.Features.Auth;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;
using Moq;
using Xunit;

namespace HomeSync.Api.Tests.Features.Auth;

public class CreateProfileCommandHandlerTests
{
    private readonly Mock<IRepository<UserProfile>> _repoMock = new();
    private readonly Mock<IUserContext> _contextMock = new();
    private readonly CreateProfileCommandHandler _sut;

    public CreateProfileCommandHandlerTests()
    {
        _repoMock
            .Setup(r => r.CreateAsync(It.IsAny<UserProfile>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((UserProfile p, CancellationToken ct) => p);

        _sut = new CreateProfileCommandHandler(_repoMock.Object, _contextMock.Object);
    }

    [Fact]
    public async Task Handle_SemFamilia_DefineOwnerIdComoUserId()
    {
        var userId = "user-abc";
        _contextMock.Setup(c => c.UserId).Returns(userId);
        _contextMock.Setup(c => c.FamilyId).Returns((string?)null);

        var profile = new UserProfile { Name = "Perfil Teste" };
        var result = await _sut.HandleAsync(new CreateProfileCommand(profile));

        result.OwnerId.Should().Be(userId);
    }

    [Fact]
    public async Task Handle_ComFamilia_DefineOwnerIdComoFamilyId()
    {
        // FamilyId tem precedência sobre UserId
        var familyId = "family-xyz";
        _contextMock.Setup(c => c.UserId).Returns("user-abc");
        _contextMock.Setup(c => c.FamilyId).Returns(familyId);

        var profile = new UserProfile { Name = "Perfil Familiar" };
        var result = await _sut.HandleAsync(new CreateProfileCommand(profile));

        result.OwnerId.Should().Be(familyId);
    }

    [Fact]
    public async Task Handle_SempreDefineCreatedAtComoUtcNow()
    {
        _contextMock.Setup(c => c.UserId).Returns("user-abc");
        _contextMock.Setup(c => c.FamilyId).Returns((string?)null);

        var antes = DateTime.UtcNow;
        var profile = new UserProfile { Name = "Perfil" };
        var result = await _sut.HandleAsync(new CreateProfileCommand(profile));
        var depois = DateTime.UtcNow;

        result.CreatedAt.Should().BeOnOrAfter(antes).And.BeOnOrBefore(depois);
    }

    [Fact]
    public async Task Handle_ChamaRepositorioCreateAsync_UmaVez()
    {
        _contextMock.Setup(c => c.UserId).Returns("user-abc");
        _contextMock.Setup(c => c.FamilyId).Returns((string?)null);

        await _sut.HandleAsync(new CreateProfileCommand(new UserProfile { Name = "Perfil" }));

        _repoMock.Verify(r => r.CreateAsync(It.IsAny<UserProfile>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_RetornaOMesmoPerfil_ComOwnerIdPreenchido()
    {
        _contextMock.Setup(c => c.UserId).Returns("user-abc");
        _contextMock.Setup(c => c.FamilyId).Returns((string?)null);

        var profile = new UserProfile { Name = "Retorno" };
        var result = await _sut.HandleAsync(new CreateProfileCommand(profile));

        result.Should().BeSameAs(profile);
        result.OwnerId.Should().NotBeNullOrEmpty();
    }
}
