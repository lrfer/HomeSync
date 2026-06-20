using FluentAssertions;
using HomeSync.Api.Features.Auth;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Moq;
using OtpNet;

namespace HomeSync.Api.Tests.Features.Auth.Commands;

public class VerifyTotpCommandHandlerTests
{
    private readonly Mock<IRepository<User>> _repoMock = new();
    private readonly IDistributedCache _cache =
        new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions()));
    private readonly Mock<ITotpSecretProtector> _protectorMock = new();
    private readonly VerifyTotpCommandHandler _sut;

    public VerifyTotpCommandHandlerTests()
    {
        _sut = new VerifyTotpCommandHandler(_repoMock.Object, _cache, _protectorMock.Object);
    }

    // Os testes usam sempre PendingToken "token-x" → semeia a chave correspondente.
    private void SetupCacheHit(string userId) => _cache.SetString("totp_pending:token-x", userId);

    private void SetupCacheMiss() { /* cache vazio = miss */ }

    [Fact]
    public async Task Handle_CacheMiss_RetornaNull()
    {
        SetupCacheMiss();

        var result = await _sut.HandleAsync(new VerifyTotpCommand("token-x", "123456"));

        result.Should().BeNull();
    }

    [Fact]
    public async Task Handle_UsuarioNaoEncontrado_RetornaNull()
    {
        SetupCacheHit("user-1");
        _repoMock.Setup(r => r.GetByIdAsync("user-1")).ReturnsAsync((User?)null);

        var result = await _sut.HandleAsync(new VerifyTotpCommand("token-x", "123456"));

        result.Should().BeNull();
    }

    [Fact]
    public async Task Handle_SecretNaoProtegido_RetornaNull()
    {
        // Arrange — segredo em texto claro no banco: Unprotect lança exceção
        SetupCacheHit("user-1");
        var user = new User { Id = "user-1", TwoFactorSecret = "JBSWY3DPEHPK3PXP" };
        _repoMock.Setup(r => r.GetByIdAsync("user-1")).ReturnsAsync(user);
        _protectorMock.Setup(p => p.Unprotect("JBSWY3DPEHPK3PXP"))
                      .Throws<InvalidOperationException>();

        // Act
        var result = await _sut.HandleAsync(new VerifyTotpCommand("token-x", "123456"));

        // Assert — acesso negado, segredo não pode ser lido
        result.Should().BeNull();
    }

    [Fact]
    public async Task Handle_CodigoTotpInvalido_RetornaNull()
    {
        var secret = "JBSWY3DPEHPK3PXP";
        SetupCacheHit("user-1");
        _repoMock.Setup(r => r.GetByIdAsync("user-1"))
                 .ReturnsAsync(new User { Id = "user-1", TwoFactorSecret = "encrypted" });
        _protectorMock.Setup(p => p.Unprotect("encrypted")).Returns(secret);

        var result = await _sut.HandleAsync(new VerifyTotpCommand("token-x", "000000"));

        result.Should().BeNull();
    }

    [Fact]
    public async Task Handle_CodigoTotpValido_RetornaUsuario()
    {
        var secret = "JBSWY3DPEHPK3PXP";
        var currentCode = new Totp(Base32Encoding.ToBytes(secret)).ComputeTotp();
        var user = new User { Id = "user-1", TwoFactorSecret = "encrypted" };

        SetupCacheHit("user-1");
        _repoMock.Setup(r => r.GetByIdAsync("user-1")).ReturnsAsync(user);
        _protectorMock.Setup(p => p.Unprotect("encrypted")).Returns(secret);

        var result = await _sut.HandleAsync(new VerifyTotpCommand("token-x", currentCode));

        result.Should().Be(user);
    }
}

public class ConfirmTwoFactorCommandHandlerTests
{
    private readonly Mock<IRepository<User>> _repoMock = new();
    private readonly IDistributedCache _cache =
        new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions()));
    private readonly Mock<ITotpSecretProtector> _protectorMock = new();
    private readonly ConfirmTwoFactorCommandHandler _sut;

    public ConfirmTwoFactorCommandHandlerTests()
    {
        _sut = new ConfirmTwoFactorCommandHandler(_repoMock.Object, _cache, _protectorMock.Object);
    }

    // Os testes usam sempre UserId "user-1" → semeia a chave de setup correspondente.
    private void SetupCacheHit(string secret) => _cache.SetString("totp_setup:user-1", secret);

    private void SetupCacheMiss() { /* cache vazio = miss */ }

    [Fact]
    public async Task Handle_CacheMiss_RetornaFalse()
    {
        SetupCacheMiss();

        var result = await _sut.HandleAsync(new ConfirmTwoFactorCommand("user-1", "123456"));

        result.Should().BeFalse();
        _protectorMock.Verify(p => p.Protect(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task Handle_CodigoInvalido_RetornaFalse_SemChamarProtect()
    {
        SetupCacheHit("JBSWY3DPEHPK3PXP");

        var result = await _sut.HandleAsync(new ConfirmTwoFactorCommand("user-1", "000000"));

        result.Should().BeFalse();
        _protectorMock.Verify(p => p.Protect(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task Handle_UsuarioNaoEncontrado_RetornaFalse()
    {
        var secret = "JBSWY3DPEHPK3PXP";
        var code = new Totp(Base32Encoding.ToBytes(secret)).ComputeTotp();
        SetupCacheHit(secret);
        _repoMock.Setup(r => r.GetByIdAsync("user-1")).ReturnsAsync((User?)null);

        var result = await _sut.HandleAsync(new ConfirmTwoFactorCommand("user-1", code));

        result.Should().BeFalse();
        _protectorMock.Verify(p => p.Protect(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task Handle_CodigoValido_ProtegeSenhaESalvaNoUsuario()
    {
        var secret = "JBSWY3DPEHPK3PXP";
        var code = new Totp(Base32Encoding.ToBytes(secret)).ComputeTotp();
        var user = new User { Id = "user-1" };

        SetupCacheHit(secret);
        _repoMock.Setup(r => r.GetByIdAsync("user-1")).ReturnsAsync(user);
        _repoMock.Setup(r => r.UpdateAsync("user-1", user)).Returns(Task.CompletedTask);
        _protectorMock.Setup(p => p.Protect(secret)).Returns("ciphertext_secret");

        var result = await _sut.HandleAsync(new ConfirmTwoFactorCommand("user-1", code));

        result.Should().BeTrue();
        user.TwoFactorSecret.Should().Be("ciphertext_secret");
        _protectorMock.Verify(p => p.Protect(secret), Times.Once);
    }
}
