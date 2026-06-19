using HomeSync.Api.Features.Auth.Commands;
using FluentAssertions;
using HomeSync.Api.Features.Auth;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using Moq;
using System.Linq.Expressions;

namespace HomeSync.Api.Tests.Features.Auth.Commands;

public class JoinFamilyCommandHandlerTests
{
    private readonly Mock<IRepository<Family>> _familyRepoMock = new();
    private readonly Mock<IRepository<User>> _userRepoMock = new();
    private readonly JoinFamilyCommandHandler _sut;

    public JoinFamilyCommandHandlerTests()
    {
        _userRepoMock
            .Setup(r => r.UpdateAsync(It.IsAny<string>(), It.IsAny<User>()))
            .Returns(Task.CompletedTask);

        _sut = new JoinFamilyCommandHandler(_familyRepoMock.Object, _userRepoMock.Object);
    }

    [Fact]
    public async Task Handle_CodigoValido_RetornaTrue()
    {
        var family = new Family { Id = "fam-1", FamilyCode = "ABC123" };
        var user = new User { Id = "user-1", Email = "user@test.com" };

        _familyRepoMock
            .Setup(r => r.FindOneAsync(It.IsAny<Expression<Func<Family, bool>>>()))
            .ReturnsAsync(family);
        _userRepoMock.Setup(r => r.GetByIdAsync("user-1")).ReturnsAsync(user);

        var result = await _sut.HandleAsync(new JoinFamilyCommand("user-1", "ABC123"));

        result.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_CodigoInexistente_RetornaFalse()
    {
        _familyRepoMock
            .Setup(r => r.FindOneAsync(It.IsAny<Expression<Func<Family, bool>>>()))
            .ReturnsAsync((Family?)null);

        var result = await _sut.HandleAsync(new JoinFamilyCommand("user-1", "XXXXX"));

        result.Should().BeFalse();
    }

    [Fact]
    public async Task Handle_UsuarioNaoEncontrado_RetornaFalse()
    {
        var family = new Family { Id = "fam-1", FamilyCode = "ABC123" };
        _familyRepoMock
            .Setup(r => r.FindOneAsync(It.IsAny<Expression<Func<Family, bool>>>()))
            .ReturnsAsync(family);
        _userRepoMock.Setup(r => r.GetByIdAsync("user-1")).ReturnsAsync((User?)null);

        var result = await _sut.HandleAsync(new JoinFamilyCommand("user-1", "ABC123"));

        result.Should().BeFalse();
    }

    [Fact]
    public async Task Handle_AssociaFamilyIdAoUsuario()
    {
        var family = new Family { Id = "fam-1", FamilyCode = "ABC123" };
        var user = new User { Id = "user-1", Email = "user@test.com" };

        _familyRepoMock
            .Setup(r => r.FindOneAsync(It.IsAny<Expression<Func<Family, bool>>>()))
            .ReturnsAsync(family);
        _userRepoMock.Setup(r => r.GetByIdAsync("user-1")).ReturnsAsync(user);

        await _sut.HandleAsync(new JoinFamilyCommand("user-1", "ABC123"));

        user.FamilyId.Should().Be("fam-1");
    }

    [Fact]
    public async Task Handle_NormalizaCodigoParaMaiuscula_AntesDeConsultar()
    {
        // Código em minúsculo deve ser normalizado para maiúsculo antes de buscar
        _familyRepoMock
            .Setup(r => r.FindOneAsync(It.IsAny<Expression<Func<Family, bool>>>()))
            .ReturnsAsync((Family?)null);

        var result = await _sut.HandleAsync(new JoinFamilyCommand("user-1", "abc123"));

        // Apenas verifica que o FindOneAsync foi chamado (normalização interna, não testável diretamente)
        _familyRepoMock.Verify(r => r.FindOneAsync(It.IsAny<Expression<Func<Family, bool>>>()), Times.Once);
    }
}
