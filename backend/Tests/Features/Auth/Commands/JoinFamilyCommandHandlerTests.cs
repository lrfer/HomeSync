using HomeSync.Api.Features.Auth.Commands;
using FluentAssertions;
using HomeSync.Api.Features.Auth;
using HomeSync.Api.Features.Auth.Services;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using Moq;
using System.Linq.Expressions;

namespace HomeSync.Api.Tests.Features.Auth.Commands;

public class JoinFamilyCommandHandlerTests
{
    private readonly Mock<IRepository<Family>> _familyRepoMock = new();
    private readonly Mock<IRepository<User>> _userRepoMock = new();
    private readonly Mock<IFamilyAdminTransferService> _transferMock = new();
    private readonly Mock<IHouseholdDataMigrationService> _dataMigrationMock = new();
    private readonly JoinFamilyCommandHandler _sut;

    public JoinFamilyCommandHandlerTests()
    {
        _userRepoMock
            .Setup(r => r.Update(It.IsAny<string>(), It.IsAny<User>()));

        _sut = new JoinFamilyCommandHandler(
            _familyRepoMock.Object,
            _userRepoMock.Object,
            _transferMock.Object,
            _dataMigrationMock.Object);
    }

    private void FamilyExists(Family family) =>
        _familyRepoMock
            .Setup(r => r.FindOneAsync(It.IsAny<Expression<Func<Family, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(family);

    [Fact]
    public async Task Handle_CodigoValido_RetornaTrue()
    {
        var family = new Family { Id = "fam-1", FamilyCode = "ABC123" };
        var user = new User { Id = "user-1", Email = "user@test.com" };

        FamilyExists(family);
        _userRepoMock.Setup(r => r.GetByIdAsync("user-1", It.IsAny<CancellationToken>())).ReturnsAsync(user);

        var result = await _sut.HandleAsync(new JoinFamilyCommand("user-1", "ABC123"));

        result.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_CodigoInexistente_RetornaFalse()
    {
        _familyRepoMock
            .Setup(r => r.FindOneAsync(It.IsAny<Expression<Func<Family, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Family?)null);

        var result = await _sut.HandleAsync(new JoinFamilyCommand("user-1", "XXXXX"));

        result.Should().BeFalse();
    }

    [Fact]
    public async Task Handle_UsuarioNaoEncontrado_RetornaFalse()
    {
        FamilyExists(new Family { Id = "fam-1", FamilyCode = "ABC123" });
        _userRepoMock.Setup(r => r.GetByIdAsync("user-1", It.IsAny<CancellationToken>())).ReturnsAsync((User?)null);

        var result = await _sut.HandleAsync(new JoinFamilyCommand("user-1", "ABC123"));

        result.Should().BeFalse();
    }

    [Fact]
    public async Task Handle_AssociaFamilyIdAoUsuario_ComoMembro()
    {
        var family = new Family { Id = "fam-1", FamilyCode = "ABC123" };
        var user = new User { Id = "user-1", Email = "user@test.com" };

        FamilyExists(family);
        _userRepoMock.Setup(r => r.GetByIdAsync("user-1", It.IsAny<CancellationToken>())).ReturnsAsync(user);

        await _sut.HandleAsync(new JoinFamilyCommand("user-1", "ABC123"));

        user.FamilyId.Should().Be("fam-1");
        user.Role.Should().Be(Roles.Member);
        _transferMock.Verify(t => t.HandleAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_AdminDeOutraFamilia_TransfereOCargoAntesDeTrocar()
    {
        // Antes: o admin entrava na família nova e a antiga ficava sem administrador (só o
        // LeaveFamily fazia a transferência).
        var family = new Family { Id = "fam-2", FamilyCode = "NOVA22" };
        var user = new User { Id = "user-1", Email = "adm@test.com", FamilyId = "fam-1", Role = Roles.FamilyAdmin };

        FamilyExists(family);
        _userRepoMock.Setup(r => r.GetByIdAsync("user-1", It.IsAny<CancellationToken>())).ReturnsAsync(user);

        await _sut.HandleAsync(new JoinFamilyCommand("user-1", "NOVA22"));

        _transferMock.Verify(t => t.HandleAsync("user-1", "fam-1", It.IsAny<CancellationToken>()), Times.Once);
        user.FamilyId.Should().Be("fam-2");
        user.Role.Should().Be(Roles.Member);
    }

    [Fact]
    public async Task Handle_MembroDeOutraFamilia_NaoTransfereNada()
    {
        var family = new Family { Id = "fam-2", FamilyCode = "NOVA22" };
        var user = new User { Id = "user-1", Email = "m@test.com", FamilyId = "fam-1", Role = Roles.Member };

        FamilyExists(family);
        _userRepoMock.Setup(r => r.GetByIdAsync("user-1", It.IsAny<CancellationToken>())).ReturnsAsync(user);

        await _sut.HandleAsync(new JoinFamilyCommand("user-1", "NOVA22"));

        _transferMock.Verify(t => t.HandleAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        user.FamilyId.Should().Be("fam-2");
    }

    [Fact]
    public async Task Handle_JaNaMesmaFamilia_RetornaTrueSemRebaixarNemEscrever()
    {
        var family = new Family { Id = "fam-1", FamilyCode = "ABC123" };
        var user = new User { Id = "user-1", Email = "adm@test.com", FamilyId = "fam-1", Role = Roles.FamilyAdmin };

        FamilyExists(family);
        _userRepoMock.Setup(r => r.GetByIdAsync("user-1", It.IsAny<CancellationToken>())).ReturnsAsync(user);

        var result = await _sut.HandleAsync(new JoinFamilyCommand("user-1", "ABC123"));

        result.Should().BeTrue();
        user.Role.Should().Be(Roles.FamilyAdmin);
        _userRepoMock.Verify(r => r.Update(It.IsAny<string>(), It.IsAny<User>()), Times.Never);
    }

    [Fact]
    public async Task Handle_SystemAdmin_MantemOCargo()
    {
        var family = new Family { Id = "fam-1", FamilyCode = "ABC123" };
        var user = new User { Id = "user-1", Email = "root@test.com", Role = Roles.SystemAdmin };

        FamilyExists(family);
        _userRepoMock.Setup(r => r.GetByIdAsync("user-1", It.IsAny<CancellationToken>())).ReturnsAsync(user);

        await _sut.HandleAsync(new JoinFamilyCommand("user-1", "ABC123"));

        user.Role.Should().Be(Roles.SystemAdmin);
        user.FamilyId.Should().Be("fam-1");
    }

    [Fact]
    public async Task Handle_NormalizaCodigoParaMaiuscula_AntesDeConsultar()
    {
        _familyRepoMock
            .Setup(r => r.FindOneAsync(It.IsAny<Expression<Func<Family, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Family?)null);

        await _sut.HandleAsync(new JoinFamilyCommand("user-1", "abc123"));

        _familyRepoMock.Verify(r => r.FindOneAsync(It.IsAny<Expression<Func<Family, bool>>>(), It.IsAny<CancellationToken>()), Times.Once);
    }
}
