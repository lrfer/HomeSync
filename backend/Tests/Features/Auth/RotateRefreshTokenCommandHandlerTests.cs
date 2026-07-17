using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Features.Auth.Commands;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;
using Moq;
using Xunit;

namespace HomeSync.Api.Tests.Features.Auth;

// R17-B3: rotação de refresh token com detecção de reuso (replay) → revoga a cadeia ativa do usuário.
public class RotateRefreshTokenCommandHandlerTests
{
    private readonly Mock<IRepository<RefreshToken>> _refreshRepo = new();
    private readonly Mock<IRepository<User>> _userRepo = new();
    private readonly Mock<ITokenService> _tokenService = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly RotateRefreshTokenCommandHandler _sut;

    public RotateRefreshTokenCommandHandlerTests()
    {
        _tokenService.Setup(t => t.GenerateRefreshToken()).Returns("novo-token");
        _sut = new RotateRefreshTokenCommandHandler(_refreshRepo.Object, _userRepo.Object, _tokenService.Object, _unitOfWork.Object);
    }

    private void SetupStoredToken(RefreshToken? token)
        => _refreshRepo
            .Setup(r => r.FindOneAsync(It.IsAny<Expression<Func<RefreshToken, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(token);

    [Fact]
    public async Task Rotate_TokenValido_RevogaAntigoEEmiteNovo()
    {
        SetupStoredToken(new RefreshToken
        {
            Id = "rt-1",
            UserId = "u1",
            Token = "antigo",
            IsRevoked = false,
            ExpiresAt = DateTime.UtcNow.AddDays(10)
        });
        _userRepo.Setup(r => r.GetByIdAsync("u1", It.IsAny<CancellationToken>()))
                 .ReturnsAsync(new User { Id = "u1", Email = "a@b.com" });

        var result = await _sut.HandleAsync(new RotateRefreshTokenCommand("antigo"));

        result.NewRefreshToken.Should().Be("novo-token"); // o cliente recebe o token BRUTO
        result.User.Id.Should().Be("u1");
        _refreshRepo.Verify(r => r.Update("rt-1", It.Is<RefreshToken>(t => t.IsRevoked)), Times.Once);
        // ...mas o que se PERSISTE é o HASH do token, nunca o valor bruto.
        _refreshRepo.Verify(r => r.CreateAsync(
            It.Is<RefreshToken>(t => t.Token == HomeSync.Api.Helpers.TokenHasher.Hash("novo-token")),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Rotate_TokenDesconhecido_LancaUnauthorized()
    {
        SetupStoredToken(null);

        var act = async () => await _sut.HandleAsync(new RotateRefreshTokenCommand("inexistente"));

        await act.Should().ThrowAsync<Exceptions.UnauthorizedException>();
        _refreshRepo.Verify(r => r.CreateAsync(It.IsAny<RefreshToken>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Rotate_TokenExpirado_LancaUnauthorized_NaoEmiteNovo()
    {
        SetupStoredToken(new RefreshToken
        {
            Id = "rt-exp",
            UserId = "u1",
            Token = "expirado",
            IsRevoked = false,
            ExpiresAt = DateTime.UtcNow.AddMinutes(-1)
        });

        var act = async () => await _sut.HandleAsync(new RotateRefreshTokenCommand("expirado"));

        await act.Should().ThrowAsync<Exceptions.UnauthorizedException>();
        _refreshRepo.Verify(r => r.CreateAsync(It.IsAny<RefreshToken>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Rotate_ReusoDeTokenRevogado_RevogaCadeiaAtiva_LancaUnauthorized()
    {
        // Replay: token já revogado sendo reapresentado → revoga TODA a cadeia ativa do usuário.
        SetupStoredToken(new RefreshToken
        {
            Id = "rt-revogado",
            UserId = "u1",
            Token = "vazado",
            IsRevoked = true,
            ExpiresAt = DateTime.UtcNow.AddDays(10)
        });
        var ativos = new List<RefreshToken>
        {
            new() { Id = "rt-a", UserId = "u1", Token = "a", IsRevoked = false },
            new() { Id = "rt-b", UserId = "u1", Token = "b", IsRevoked = false }
        };
        _refreshRepo
            .Setup(r => r.FindAsync(It.IsAny<Expression<Func<RefreshToken, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ativos);

        var act = async () => await _sut.HandleAsync(new RotateRefreshTokenCommand("vazado"));

        await act.Should().ThrowAsync<Exceptions.UnauthorizedException>();
        // Cada token ativo da cadeia foi revogado.
        _refreshRepo.Verify(r => r.Update(It.IsAny<string>(), It.Is<RefreshToken>(t => t.IsRevoked)), Times.Exactly(2));
        ativos.Should().OnlyContain(t => t.IsRevoked);
        // A revogação é PERSISTIDA antes do throw (o MediatorBus não commitaria após a exceção).
        _unitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Once);
        // Nenhum token novo é emitido em caso de replay.
        _refreshRepo.Verify(r => r.CreateAsync(It.IsAny<RefreshToken>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
