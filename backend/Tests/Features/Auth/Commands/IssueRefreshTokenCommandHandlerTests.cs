using FluentAssertions;
using HomeSync.Api.Features.Auth.Commands;
using HomeSync.Api.Helpers;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;
using Moq;

namespace HomeSync.Api.Tests.Features.Auth.Commands;

public class IssueRefreshTokenCommandHandlerTests
{
    [Fact]
    public async Task Handle_PersisteOHash_ERetornaOTokenBruto()
    {
        var repo = new Mock<IRepository<RefreshToken>>();
        var tokenService = new Mock<ITokenService>();
        tokenService.Setup(t => t.GenerateRefreshToken()).Returns("token-bruto");

        RefreshToken? saved = null;
        repo.Setup(r => r.CreateAsync(It.IsAny<RefreshToken>(), It.IsAny<CancellationToken>()))
            .Callback<RefreshToken, CancellationToken>((rt, _) => saved = rt)
            .ReturnsAsync((RefreshToken rt, CancellationToken _) => rt);

        var sut = new IssueRefreshTokenCommandHandler(repo.Object, tokenService.Object);
        var returned = await sut.HandleAsync(new IssueRefreshTokenCommand("u1"));

        returned.Should().Be("token-bruto");                        // o cliente recebe o BRUTO
        saved!.Token.Should().Be(TokenHasher.Hash("token-bruto"));  // o banco guarda o HASH
        saved.Token.Should().NotBe("token-bruto");
    }
}
