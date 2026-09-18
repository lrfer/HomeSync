using HomeSync.Api.Features.Auth.Commands;
using FluentAssertions;
using HomeSync.Api.Features.Auth;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Architecture.Security;
using Moq;

namespace HomeSync.Api.Tests.Features.Auth.Commands;

public class CreateUserCommandHandlerTests
{
    private readonly Mock<IRepository<User>> _repoMock = new();
    private readonly Mock<ISuperAdminPolicy> _policyMock = new();
    private readonly Mock<HomeSync.Api.Architecture.CQRS.IMediatorBus> _mediatorMock = new();
    private readonly CreateUserCommandHandler _sut;

    public CreateUserCommandHandlerTests()
    {
        _repoMock.Setup(r => r.CreateAsync(It.IsAny<User>(), It.IsAny<CancellationToken>())).ReturnsAsync((User u, CancellationToken ct) => u);
        _policyMock.Setup(p => p.IsSuperAdmin(It.IsAny<string>())).Returns(false);
        _sut = new CreateUserCommandHandler(_repoMock.Object, _policyMock.Object, _mediatorMock.Object);
    }

    [Fact]
    public async Task Handle_NormalizaEmailParaMinusculas()
    {
        var command = new CreateUserCommand("JOAO@TEST.COM", "João", "password", null);

        var result = await _sut.HandleAsync(command);

        result.Email.Should().Be("joao@test.com");
        result.PasswordHash.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task Handle_RemoveEspacosDoEmail()
    {
        var command = new CreateUserCommand("  maria@test.com  ", "Maria", "password", null);

        var result = await _sut.HandleAsync(command);

        result.Email.Should().Be("maria@test.com");
    }

    [Fact]
    public async Task Handle_DefineCreatedAtComoUtcNow()
    {
        var antes = DateTime.UtcNow;
        var command = new CreateUserCommand("ana@test.com", "Ana", "password", null);

        var result = await _sut.HandleAsync(command);

        result.CreatedAt.Should().BeOnOrAfter(antes).And.BeOnOrBefore(DateTime.UtcNow);
    }

    [Fact]
    public async Task Handle_ChamaCreateAsyncUmaVez()
    {
        var command = new CreateUserCommand("pedro@test.com", "Pedro", "password", null);

        await _sut.HandleAsync(command);

        _repoMock.Verify(r => r.CreateAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_SemSenha_ContaGoogle_NaoGeraHash()
    {
        var result = await _sut.HandleAsync(new CreateUserCommand(
            "bia@gmail.com", "Bia", Password: null, FamilyCode: null, GoogleSubject: "sub-9", PictureUrl: "https://foto"));

        result.PasswordHash.Should().BeNull("conta criada pelo Google não tem senha local");
        result.GoogleSubject.Should().Be("sub-9");
        result.PictureUrl.Should().Be("https://foto");
    }
}
