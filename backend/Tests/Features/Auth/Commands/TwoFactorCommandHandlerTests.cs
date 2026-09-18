using System.Linq;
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
    private readonly HomeSync.Api.Features.Auth.Services.InMemoryLoginAttemptTracker _attempts = new();
    private readonly VerifyTotpCommandHandler _sut;

    public VerifyTotpCommandHandlerTests()
    {
        _sut = new VerifyTotpCommandHandler(_repoMock.Object, _cache, _protectorMock.Object, _attempts);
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
        // R13-QA4: o pending token deve ser consumido (proteção contra replay).
        _cache.GetString(Models.CacheKeys.GetTotpPendingKey("token-x")).Should().BeNull();
    }

    // ── R24-S1: código TOTP não vale duas vezes ──────────────────────

    [Fact]
    public async Task Handle_MesmoCodigoComOutroTokenPendente_ERecusado()
    {
        var secret = "JBSWY3DPEHPK3PXP";
        var codigo = new Totp(Base32Encoding.ToBytes(secret)).ComputeTotp();
        var user = new User { Id = "user-1", Email = "a@test.com", TwoFactorSecret = "encrypted" };
        _repoMock.Setup(r => r.GetByIdAsync("user-1")).ReturnsAsync(user);
        _protectorMock.Setup(p => p.Unprotect("encrypted")).Returns(secret);

        SetupCacheHit("user-1");
        (await _sut.HandleAsync(new VerifyTotpCommand("token-x", codigo))).Should().Be(user);

        // Quem viu o código faz login com a senha, ganha OUTRO token pendente e tenta reusar.
        _cache.SetString(Models.CacheKeys.GetTotpPendingKey("token-y"), "user-1");
        (await _sut.HandleAsync(new VerifyTotpCommand("token-y", codigo))).Should().BeNull();
    }

    [Fact]
    public async Task Handle_CodigoReusado_ContaNoLockoutComoFalha()
    {
        var secret = "JBSWY3DPEHPK3PXP";
        var codigo = new Totp(Base32Encoding.ToBytes(secret)).ComputeTotp();
        var user = new User { Id = "user-1", Email = "a@test.com", TwoFactorSecret = "encrypted" };
        _repoMock.Setup(r => r.GetByIdAsync("user-1")).ReturnsAsync(user);
        _protectorMock.Setup(p => p.Unprotect("encrypted")).Returns(secret);

        SetupCacheHit("user-1");
        await _sut.HandleAsync(new VerifyTotpCommand("token-x", codigo));

        for (int i = 0; i < HomeSync.Api.Features.Auth.Services.LoginAttemptPolicy.MaxAttemptsPerClient; i++)
        {
            _cache.SetString(Models.CacheKeys.GetTotpPendingKey($"t{i}"), "user-1");
            await _sut.HandleAsync(new VerifyTotpCommand($"t{i}", codigo));
        }

        (await _attempts.IsLockedOutAsync("a@test.com", null)).Should().BeTrue();
    }

    // ── R23-S2: limite de tentativas ─────────────────────────────────

    private const string Secret = "JBSWY3DPEHPK3PXP";
    private const string Email = "admin@test.com";

    private User PrepararAdmin()
    {
        var user = new User { Id = "user-1", Email = Email, TwoFactorSecret = "encrypted" };
        SetupCacheHit("user-1");
        _repoMock.Setup(r => r.GetByIdAsync("user-1")).ReturnsAsync(user);
        _protectorMock.Setup(p => p.Unprotect("encrypted")).Returns(Secret);
        return user;
    }

    private static string CodigoErrado()
    {
        // Garante um código fora da janela aceita (atual ± 1 passo), sem depender de sorte.
        var totp = new Totp(Base32Encoding.ToBytes(Secret));
        var validos = new[] { -30, 0, 30 }.Select(d => totp.ComputeTotp(DateTime.UtcNow.AddSeconds(d))).ToHashSet();
        for (var i = 0; ; i++)
        {
            var c = i.ToString("D6");
            if (!validos.Contains(c)) return c;
        }
    }

    [Fact]
    public async Task Handle_CodigoErrado_ContaNoLockoutDaConta()
    {
        PrepararAdmin();

        await _sut.HandleAsync(new VerifyTotpCommand("token-x", CodigoErrado(), "10.0.0.1"));

        // Mesmos contadores da senha: 8 falhas do mesmo IP travam.
        for (int i = 1; i < HomeSync.Api.Features.Auth.Services.LoginAttemptPolicy.MaxAttemptsPerClient; i++)
            await _attempts.RegisterFailureAsync(Email, "10.0.0.1");
        (await _attempts.IsLockedOutAsync(Email, "10.0.0.1")).Should().BeTrue();
    }

    [Fact]
    public async Task Handle_TokenPendenteQueimaDepoisDoLimiteDeTentativas()
    {
        PrepararAdmin();
        var errado = CodigoErrado();

        for (int i = 0; i < VerifyTotpCommandHandler.MaxAttemptsPerPendingToken; i++)
            (await _sut.HandleAsync(new VerifyTotpCommand("token-x", errado, "10.0.0.2"))).Should().BeNull();

        _cache.GetString(Models.CacheKeys.GetTotpPendingKey("token-x"))
            .Should().BeNull("esgotadas as tentativas, é preciso digitar a senha de novo");

        // Nem o código CERTO serve mais com esse token.
        var certo = new Totp(Base32Encoding.ToBytes(Secret)).ComputeTotp();
        (await _sut.HandleAsync(new VerifyTotpCommand("token-x", certo, "10.0.0.2"))).Should().BeNull();
    }

    [Fact]
    public async Task Handle_ContaTravada_LancaTooManyRequests_EQueimaOToken()
    {
        PrepararAdmin();
        for (int i = 0; i < HomeSync.Api.Features.Auth.Services.LoginAttemptPolicy.MaxAttemptsPerClient; i++)
            await _attempts.RegisterFailureAsync(Email, "10.0.0.3");

        var certo = new Totp(Base32Encoding.ToBytes(Secret)).ComputeTotp();
        var act = async () => await _sut.HandleAsync(new VerifyTotpCommand("token-x", certo, "10.0.0.3"));

        await act.Should().ThrowAsync<Exceptions.TooManyRequestsException>();
        _cache.GetString(Models.CacheKeys.GetTotpPendingKey("token-x")).Should().BeNull();
    }

    [Fact]
    public async Task Handle_Sucesso_ZeraOContador()
    {
        PrepararAdmin();
        for (int i = 0; i < 3; i++) await _attempts.RegisterFailureAsync(Email, "10.0.0.4");

        var certo = new Totp(Base32Encoding.ToBytes(Secret)).ComputeTotp();
        (await _sut.HandleAsync(new VerifyTotpCommand("token-x", certo, "10.0.0.4"))).Should().NotBeNull();

        // Depois do reset, 7 falhas ainda não travam — o contador começou de novo.
        for (int i = 0; i < HomeSync.Api.Features.Auth.Services.LoginAttemptPolicy.MaxAttemptsPerClient - 1; i++)
            await _attempts.RegisterFailureAsync(Email, "10.0.0.4");
        (await _attempts.IsLockedOutAsync(Email, "10.0.0.4")).Should().BeFalse();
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
        // R16-S3: o pendente é gravado cifrado. Nos testes, o valor semeado é o próprio
        // segredo em claro → Unprotect identidade simula a descriptografia bem-sucedida.
        _protectorMock.Setup(p => p.Unprotect(It.IsAny<string>())).Returns<string>(s => s);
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
    public async Task Handle_PendenteCorrompido_RetornaFalse()
    {
        // R16-S3: se o pendente cifrado não descriptografa, nega sem verificar/persistir.
        SetupCacheHit("cifra_invalida");
        _protectorMock.Setup(p => p.Unprotect("cifra_invalida")).Throws<FormatException>();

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
        _repoMock.Setup(r => r.Update("user-1", user));
        _protectorMock.Setup(p => p.Protect(secret)).Returns("ciphertext_secret");

        var result = await _sut.HandleAsync(new ConfirmTwoFactorCommand("user-1", code));

        result.Should().BeTrue();
        user.TwoFactorSecret.Should().Be("ciphertext_secret");
        // R24-S1: o código da confirmação fica gasto — não serve para logar em seguida.
        _cache.GetString(Models.CacheKeys.GetTotpLastStepKey("user-1")).Should().NotBeNull();
        _protectorMock.Verify(p => p.Protect(secret), Times.Once);
        // R13-QA4: o segredo pendente de setup deve ser consumido após confirmar.
        _cache.GetString(Models.CacheKeys.GetTotpSetupKey("user-1")).Should().BeNull();
    }
}

public class SetupTwoFactorCommandHandlerTests
{
    private readonly Mock<IRepository<User>> _repoMock = new();
    private readonly IDistributedCache _cache =
        new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions()));
    private readonly Mock<ITotpSecretProtector> _protectorMock = new();
    private readonly SetupTwoFactorCommandHandler _sut;

    public SetupTwoFactorCommandHandlerTests()
    {
        // Protector fake: prefixa "enc:" para simular cifragem em repouso.
        _protectorMock.Setup(p => p.Protect(It.IsAny<string>())).Returns<string>(s => "enc:" + s);
        _sut = new SetupTwoFactorCommandHandler(_repoMock.Object, _cache, _protectorMock.Object);
    }

    [Fact]
    public async Task Handle_UsuarioNaoEncontrado_LancaNotFound()
    {
        _repoMock.Setup(r => r.GetByIdAsync("u-x", It.IsAny<CancellationToken>())).ReturnsAsync((User?)null);

        await _sut.Invoking(s => s.HandleAsync(new SetupTwoFactorCommand("u-x")))
                  .Should().ThrowAsync<HomeSync.Api.Exceptions.NotFoundException>();
    }

    [Fact]
    public async Task Handle_UsuarioValido_GeraSegredoEGravaNoCache()
    {
        _repoMock.Setup(r => r.GetByIdAsync("u-1", It.IsAny<CancellationToken>()))
                 .ReturnsAsync(new User { Id = "u-1", Email = "user@test.com" });

        var dto = await _sut.HandleAsync(new SetupTwoFactorCommand("u-1"));

        dto.Secret.Should().NotBeNullOrEmpty();
        dto.QrUri.Should().StartWith("otpauth://totp/");
        // R16-S3: o segredo pendente fica no cache CIFRADO (não em texto claro),
        // enquanto o DTO devolve o segredo em claro para o cliente configurar o autenticador.
        var cached = _cache.GetString(Models.CacheKeys.GetTotpSetupKey("u-1"));
        cached.Should().Be("enc:" + dto.Secret);
        cached.Should().NotBe(dto.Secret);
    }
}

public class DisableTwoFactorCommandHandlerTests
{
    private readonly Mock<IRepository<User>> _repoMock = new();
    private readonly DisableTwoFactorCommandHandler _sut;

    public DisableTwoFactorCommandHandlerTests()
    {
        _sut = new DisableTwoFactorCommandHandler(_repoMock.Object);
    }

    [Fact]
    public async Task Handle_UsuarioNaoEncontrado_LancaNotFound()
    {
        _repoMock.Setup(r => r.GetByIdAsync("u-x", It.IsAny<CancellationToken>())).ReturnsAsync((User?)null);

        await _sut.Invoking(s => s.HandleAsync(new DisableTwoFactorCommand("u-x")))
                  .Should().ThrowAsync<HomeSync.Api.Exceptions.NotFoundException>();
    }

    [Fact]
    public async Task Handle_UsuarioValido_ZeraSegredoEPersiste()
    {
        var user = new User { Id = "u-1", TwoFactorSecret = "cifrado" };
        _repoMock.Setup(r => r.GetByIdAsync("u-1", It.IsAny<CancellationToken>())).ReturnsAsync(user);
        _repoMock.Setup(r => r.Update("u-1", user));

        await _sut.HandleAsync(new DisableTwoFactorCommand("u-1"));

        user.TwoFactorSecret.Should().BeNull();
        _repoMock.Verify(r => r.Update("u-1", user), Times.Once);
    }
}
