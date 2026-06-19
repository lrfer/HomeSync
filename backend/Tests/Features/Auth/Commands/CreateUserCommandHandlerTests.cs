using HomeSync.Api.Features.Auth.Commands;
using FluentAssertions;
using HomeSync.Api.Features.Auth;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using Moq;

namespace HomeSync.Api.Tests.Features.Auth.Commands;

public class CreateUserCommandHandlerTests
{
    private readonly Mock<IRepository<User>> _repoMock = new();
    private readonly CreateUserCommandHandler _sut;

    public CreateUserCommandHandlerTests()
    {
        _repoMock.Setup(r => r.CreateAsync(It.IsAny<User>(), It.IsAny<CancellationToken>())).ReturnsAsync((User u, CancellationToken ct) => u);
        _sut = new CreateUserCommandHandler(_repoMock.Object);
    }

    [Fact]
    public async Task Handle_NormalizaEmailParaMinusculas()
    {
        var user = new User { Email = "JOAO@TEST.COM", Name = "João" };

        var result = await _sut.HandleAsync(new CreateUserCommand(user));

        result.Email.Should().Be("joao@test.com");
    }

    [Fact]
    public async Task Handle_RemoveEspacosDoEmail()
    {
        var user = new User { Email = "  maria@test.com  ", Name = "Maria" };

        var result = await _sut.HandleAsync(new CreateUserCommand(user));

        result.Email.Should().Be("maria@test.com");
    }

    [Fact]
    public async Task Handle_DefineCreatedAtComoUtcNow()
    {
        var antes = DateTime.UtcNow;
        var user = new User { Email = "ana@test.com", Name = "Ana" };

        var result = await _sut.HandleAsync(new CreateUserCommand(user));

        result.CreatedAt.Should().BeOnOrAfter(antes).And.BeOnOrBefore(DateTime.UtcNow);
    }

    [Fact]
    public async Task Handle_ChamaCreateAsyncUmaVez()
    {
        var user = new User { Email = "pedro@test.com", Name = "Pedro" };

        await _sut.HandleAsync(new CreateUserCommand(user));

        _repoMock.Verify(r => r.CreateAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()), Times.Once);
    }
}
