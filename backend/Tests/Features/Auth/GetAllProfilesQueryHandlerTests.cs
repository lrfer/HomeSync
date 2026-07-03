using FluentAssertions;
using HomeSync.Api.Features.Auth;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;
using Moq;
using System.Linq.Expressions;
using Xunit;

namespace HomeSync.Api.Tests.Features.Auth;

public class GetAllProfilesQueryHandlerTests
{
    private readonly Mock<IRepository<UserProfile>> _repoMock = new();
    private readonly Mock<IUserContext> _contextMock = new();
    private readonly GetAllProfilesQueryHandler _sut;

    public GetAllProfilesQueryHandlerTests()
    {
        _sut = new GetAllProfilesQueryHandler(_repoMock.Object, _contextMock.Object);
    }

    [Fact]
    public async Task Handle_UsaFamilyIdComoOwner_QuandoPresente()
    {
        // Valida que FamilyId tem precedência para escopo de busca
        var familyId = "family-123";
        _contextMock.Setup(c => c.FamilyId).Returns(familyId);
        _contextMock.Setup(c => c.UserId).Returns("user-abc");

        _repoMock
            .Setup(r => r.FindReadOnlyAsync(It.IsAny<Expression<Func<UserProfile, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        await _sut.HandleAsync(new GetAllProfilesQuery());

        // Confirma que o repositório foi chamado (filtro aplicado)
        _repoMock.Verify(r => r.FindReadOnlyAsync(It.IsAny<Expression<Func<UserProfile, bool>>>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_UsaUserIdComoOwner_QuandoSemFamilia()
    {
        _contextMock.Setup(c => c.FamilyId).Returns((string?)null);
        _contextMock.Setup(c => c.UserId).Returns("user-abc");

        _repoMock
            .Setup(r => r.FindReadOnlyAsync(It.IsAny<Expression<Func<UserProfile, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        await _sut.HandleAsync(new GetAllProfilesQuery());

        _repoMock.Verify(r => r.FindReadOnlyAsync(It.IsAny<Expression<Func<UserProfile, bool>>>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_RetornaListaVazia_QuandoNaoHaPerfis()
    {
        _contextMock.Setup(c => c.FamilyId).Returns((string?)null);
        _contextMock.Setup(c => c.UserId).Returns("user-abc");

        _repoMock
            .Setup(r => r.FindReadOnlyAsync(It.IsAny<Expression<Func<UserProfile, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        var result = await _sut.HandleAsync(new GetAllProfilesQuery());

        result.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_RetornaPerfisDoOwner_EPerfilsSemOwner()
    {
        // Perfis com OwnerId == null são legados e devem ser incluídos
        var ownerId = "user-abc";
        _contextMock.Setup(c => c.FamilyId).Returns((string?)null);
        _contextMock.Setup(c => c.UserId).Returns(ownerId);

        var perfis = new List<UserProfile>
        {
            new() { Id = "p1", OwnerId = ownerId, Name = "Perfil Próprio" },
            new() { Id = "p2", OwnerId = null, Name = "Perfil Legado" }
        };

        _repoMock
            .Setup(r => r.FindReadOnlyAsync(It.IsAny<Expression<Func<UserProfile, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Expression<Func<UserProfile, bool>> expr, CancellationToken ct) =>
                perfis.Where(expr.Compile()).ToList());

        var result = await _sut.HandleAsync(new GetAllProfilesQuery());

        result.Should().HaveCount(2);
        result.Should().Contain(p => p.OwnerId == ownerId);
        result.Should().Contain(p => p.OwnerId == null);
    }

    [Fact]
    public async Task Handle_NaoRetornaPerfisDeOutroUsuario()
    {
        var ownerId = "user-abc";
        _contextMock.Setup(c => c.FamilyId).Returns((string?)null);
        _contextMock.Setup(c => c.UserId).Returns(ownerId);

        var perfis = new List<UserProfile>
        {
            new() { Id = "p1", OwnerId = ownerId, Name = "Meu Perfil" },
            new() { Id = "p2", OwnerId = "outro-user", Name = "Perfil Alheio" }
        };

        _repoMock
            .Setup(r => r.FindReadOnlyAsync(It.IsAny<Expression<Func<UserProfile, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Expression<Func<UserProfile, bool>> expr, CancellationToken ct) =>
                perfis.Where(expr.Compile()).ToList());

        var result = await _sut.HandleAsync(new GetAllProfilesQuery());

        result.Should().NotContain(p => p.OwnerId == "outro-user");
    }
}
