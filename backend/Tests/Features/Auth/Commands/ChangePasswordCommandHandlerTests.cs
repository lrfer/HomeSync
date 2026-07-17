using System.Linq.Expressions;
using FluentAssertions;
using HomeSync.Api.DTOs.Requests;
using HomeSync.Api.Features.Auth.Commands;
using HomeSync.Api.Helpers;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using Moq;

namespace HomeSync.Api.Tests.Features.Auth.Commands;

public class ChangePasswordCommandHandlerTests
{
    private readonly Mock<IRepository<User>> _userRepo = new();
    private readonly Mock<IRepository<RefreshToken>> _refreshRepo = new();
    private readonly ChangePasswordCommandHandler _sut;

    public ChangePasswordCommandHandlerTests()
    {
        _sut = new ChangePasswordCommandHandler(_userRepo.Object, _refreshRepo.Object);
    }

    [Fact]
    public async Task Handle_TrocaSenha_ERevogaTodosOsRefreshTokens()
    {
        var user = new User { Id = "u1", Email = "a@b.com", PasswordHash = PasswordHasher.HashPassword("velha") };
        _userRepo.Setup(r => r.GetByIdAsync("u1", It.IsAny<CancellationToken>())).ReturnsAsync(user);
        var tokens = new List<RefreshToken>
        {
            new() { Id = "rt-1", UserId = "u1", Token = "h1", IsRevoked = false },
            new() { Id = "rt-2", UserId = "u1", Token = "h2", IsRevoked = false },
        };
        _refreshRepo
            .Setup(r => r.FindAsync(It.IsAny<Expression<Func<RefreshToken, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(tokens);

        await _sut.HandleAsync(new ChangePasswordCommand("u1",
            new ChangePasswordRequest { CurrentPassword = "velha", NewPassword = "NovaSenha123!" }));

        PasswordHasher.VerifyPassword("NovaSenha123!", user.PasswordHash).Should().BeTrue();
        tokens.Should().OnlyContain(t => t.IsRevoked);
        _refreshRepo.Verify(r => r.Update(It.IsAny<string>(), It.Is<RefreshToken>(t => t.IsRevoked)), Times.Exactly(2));
    }

    [Fact]
    public async Task Handle_SenhaAtualErrada_LancaBadRequest_NaoRevoga()
    {
        var user = new User { Id = "u1", Email = "a@b.com", PasswordHash = PasswordHasher.HashPassword("velha") };
        _userRepo.Setup(r => r.GetByIdAsync("u1", It.IsAny<CancellationToken>())).ReturnsAsync(user);

        var act = async () => await _sut.HandleAsync(new ChangePasswordCommand("u1",
            new ChangePasswordRequest { CurrentPassword = "errada", NewPassword = "NovaSenha123!" }));

        await act.Should().ThrowAsync<HomeSync.Api.Exceptions.BadRequestException>();
        _refreshRepo.Verify(r => r.Update(It.IsAny<string>(), It.IsAny<RefreshToken>()), Times.Never);
    }
}
