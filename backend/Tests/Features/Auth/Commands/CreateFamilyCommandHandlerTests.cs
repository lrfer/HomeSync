using HomeSync.Api.Features.Auth.Commands;
using FluentAssertions;
using HomeSync.Api.Features.Auth;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using Moq;
using System.Linq.Expressions;

namespace HomeSync.Api.Tests.Features.Auth.Commands;

public class CreateFamilyCommandHandlerTests
{
    private readonly Mock<IRepository<Family>> _familyRepoMock = new();
    private readonly Mock<IRepository<User>> _userRepoMock = new();
    private readonly CreateFamilyCommandHandler _sut;

    public CreateFamilyCommandHandlerTests()
    {
        // Código único — FindOneAsync retorna null para simular que não existe conflito
        _familyRepoMock
            .Setup(r => r.FindOneAsync(It.IsAny<Expression<Func<Family, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Family?)null);

        _familyRepoMock
            .Setup(r => r.CreateAsync(It.IsAny<Family>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Family f, CancellationToken ct) => f);

        _userRepoMock
            .Setup(r => r.UpdateAsync(It.IsAny<string>(), It.IsAny<User>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        _sut = new CreateFamilyCommandHandler(_familyRepoMock.Object, _userRepoMock.Object);
    }

    [Fact]
    public async Task Handle_CriaFamiliaComNomeCorreto()
    {
        _userRepoMock.Setup(r => r.GetByIdAsync("user-1", It.IsAny<CancellationToken>())).ReturnsAsync((User?)null);

        var result = await _sut.HandleAsync(new CreateFamilyCommand("Família Silva", "user-1"));

        result.Name.Should().Be("Família Silva");
        result.CreatorUserId.Should().Be("user-1");
    }

    [Fact]
    public async Task Handle_GeraFamilyCodeDe6Caracteres()
    {
        _userRepoMock.Setup(r => r.GetByIdAsync("user-1", It.IsAny<CancellationToken>())).ReturnsAsync((User?)null);

        var result = await _sut.HandleAsync(new CreateFamilyCommand("Família", "user-1"));

        result.FamilyCode.Should().HaveLength(6);
        result.FamilyCode.Should().MatchRegex("^[A-Z0-9]{6}$");
    }

    [Fact]
    public async Task Handle_DefineCreatedAtComoUtcNow()
    {
        _userRepoMock.Setup(r => r.GetByIdAsync("user-1", It.IsAny<CancellationToken>())).ReturnsAsync((User?)null);

        var antes = DateTime.UtcNow;
        var result = await _sut.HandleAsync(new CreateFamilyCommand("Família", "user-1"));
        var depois = DateTime.UtcNow;

        result.CreatedAt.Should().BeOnOrAfter(antes).And.BeOnOrBefore(depois);
    }

    [Fact]
    public async Task Handle_PromoveCreatorParaFamilyAdmin_QuandoExiste()
    {
        var creator = new User { Id = "user-1", Email = "admin@test.com", Role = Roles.Member, AllowedTabs = new List<string>() };
        _userRepoMock.Setup(r => r.GetByIdAsync("user-1", It.IsAny<CancellationToken>())).ReturnsAsync(creator);

        await _sut.HandleAsync(new CreateFamilyCommand("Família", "user-1"));

        creator.Role.Should().Be(Roles.FamilyAdmin);
    }

    [Fact]
    public async Task Handle_AssociaFamilyIdAoCreator_QuandoExiste()
    {
        var creator = new User { Id = "user-1", Email = "admin@test.com", Role = Roles.Member, AllowedTabs = new List<string>() };
        _userRepoMock.Setup(r => r.GetByIdAsync("user-1", It.IsAny<CancellationToken>())).ReturnsAsync(creator);

        var result = await _sut.HandleAsync(new CreateFamilyCommand("Família", "user-1"));

        creator.FamilyId.Should().Be(result.Id);
    }

    [Fact]
    public async Task Handle_ChamaCreateAsync_UmaVez()
    {
        _userRepoMock.Setup(r => r.GetByIdAsync("user-1", It.IsAny<CancellationToken>())).ReturnsAsync((User?)null);

        await _sut.HandleAsync(new CreateFamilyCommand("Família", "user-1"));

        _familyRepoMock.Verify(r => r.CreateAsync(It.IsAny<Family>(), It.IsAny<CancellationToken>()), Times.Once);
    }
}
