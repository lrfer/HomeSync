using FluentAssertions;
using HomeSync.Api.Features.Auth;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using Moq;

namespace HomeSync.Api.Tests.Features.Auth.Queries;

public class GetFamilyMembersQueryHandlerTests
{
    private readonly Mock<IRepository<User>> _repoMock = new();
    private readonly GetFamilyMembersQueryHandler _sut;

    public GetFamilyMembersQueryHandlerTests()
    {
        _sut = new GetFamilyMembersQueryHandler(_repoMock.Object);
    }

    [Fact]
    public async Task Handle_RetornaUsuariosDaMesmFamilia()
    {
        var members = new List<User>
        {
            new() { Id = "user-1", Name = "Ana", FamilyId = "family-1" },
            new() { Id = "user-2", Name = "Carlos", FamilyId = "family-1" }
        };
        _repoMock
            .Setup(r => r.FindReadOnlyAsync(It.IsAny<System.Linq.Expressions.Expression<Func<User, bool>>>()))
            .ReturnsAsync(members);

        var result = await _sut.HandleAsync(new GetFamilyMembersQuery("family-1"));

        result.Should().HaveCount(2);
        result.Should().Contain(u => u.Name == "Ana");
        result.Should().Contain(u => u.Name == "Carlos");
    }

    [Fact]
    public async Task Handle_FamiliaSemMembros_RetornaListaVazia()
    {
        _repoMock
            .Setup(r => r.FindReadOnlyAsync(It.IsAny<System.Linq.Expressions.Expression<Func<User, bool>>>()))
            .ReturnsAsync(new List<User>());

        var result = await _sut.HandleAsync(new GetFamilyMembersQuery("family-vazia"));

        result.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_ChamaFindAsyncUmaVez()
    {
        _repoMock
            .Setup(r => r.FindReadOnlyAsync(It.IsAny<System.Linq.Expressions.Expression<Func<User, bool>>>()))
            .ReturnsAsync(new List<User>());

        await _sut.HandleAsync(new GetFamilyMembersQuery("family-1"));

        _repoMock.Verify(
            r => r.FindReadOnlyAsync(It.IsAny<System.Linq.Expressions.Expression<Func<User, bool>>>()),
            Times.Once);
    }
}
