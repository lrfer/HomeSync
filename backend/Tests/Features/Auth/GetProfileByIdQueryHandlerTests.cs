using FluentAssertions;
using HomeSync.Api.Features.Auth;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using Moq;

namespace HomeSync.Api.Tests.Features.Auth;

public class GetProfileByIdQueryHandlerTests
{
    private readonly Mock<IRepository<UserProfile>> _repoMock = new();
    private readonly GetProfileByIdQueryHandler _sut;

    public GetProfileByIdQueryHandlerTests()
    {
        _sut = new GetProfileByIdQueryHandler(_repoMock.Object);
    }

    [Fact]
    public async Task Handle_IdExistente_RetornaPerfil()
    {
        var profile = new UserProfile { Id = "p-1", Name = "Luiz", OwnerId = "user-1" };
        _repoMock.Setup(r => r.GetByIdAsync("p-1")).ReturnsAsync(profile);

        var result = await _sut.HandleAsync(new GetProfileByIdQuery("p-1"));

        result.Should().NotBeNull();
        result!.Name.Should().Be("Luiz");
    }

    [Fact]
    public async Task Handle_IdInexistente_RetornaNull()
    {
        _repoMock.Setup(r => r.GetByIdAsync(It.IsAny<string>())).ReturnsAsync((UserProfile?)null);

        var result = await _sut.HandleAsync(new GetProfileByIdQuery("id-nao-existe"));

        result.Should().BeNull();
    }
}
