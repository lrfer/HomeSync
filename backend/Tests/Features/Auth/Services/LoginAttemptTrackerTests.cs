using FluentAssertions;
using HomeSync.Api.Features.Auth.Services;

namespace HomeSync.Api.Tests.Features.Auth.Services;

/// <summary>
/// Cobre a implementação em memória, que segue a MESMA política da de Redis
/// (<see cref="LoginAttemptPolicy"/>). Os dois defeitos que o comitê apontou na versão anterior —
/// janela que deslizava a cada falha e trava única por e-mail usável como DoS — têm teste aqui.
/// </summary>
public class LoginAttemptTrackerTests
{
    private const string Email = "vitima@test.com";
    private DateTime _agora = new(2026, 9, 17, 12, 0, 0, DateTimeKind.Utc);
    private readonly InMemoryLoginAttemptTracker _sut;

    public LoginAttemptTrackerTests()
    {
        _sut = new InMemoryLoginAttemptTracker(() => _agora);
    }

    private async Task Falhar(int vezes, string ip)
    {
        for (int i = 0; i < vezes; i++) await _sut.RegisterFailureAsync(Email, ip);
    }

    [Fact]
    public async Task AbaixoDoLimite_NaoTrava()
    {
        await Falhar(LoginAttemptPolicy.MaxAttemptsPerClient - 1, "1.1.1.1");
        (await _sut.IsLockedOutAsync(Email, "1.1.1.1")).Should().BeFalse();
    }

    [Fact]
    public async Task NoLimitePorIp_TravaAqueleIp()
    {
        await Falhar(LoginAttemptPolicy.MaxAttemptsPerClient, "1.1.1.1");
        (await _sut.IsLockedOutAsync(Email, "1.1.1.1")).Should().BeTrue();
    }

    /// <summary>R23-S3: o atacante trava o próprio IP, não a vítima em outro lugar.</summary>
    [Fact]
    public async Task TravaPorIp_NaoAtingeAVitimaEmOutroIp()
    {
        await Falhar(LoginAttemptPolicy.MaxAttemptsPerClient, "6.6.6.6");
        (await _sut.IsLockedOutAsync(Email, "200.1.2.3")).Should().BeFalse();
    }

    /// <summary>Ataque distribuído: cada IP abaixo do limite, a soma trava a conta toda.</summary>
    [Fact]
    public async Task AtaqueDistribuido_TravaAContaEmQualquerIp()
    {
        var porIp = LoginAttemptPolicy.MaxAttemptsPerClient - 1;
        var ips = (int)Math.Ceiling((double)LoginAttemptPolicy.MaxAttemptsPerAccount / porIp);
        for (int i = 0; i < ips; i++) await Falhar(porIp, $"10.0.0.{i}");

        (await _sut.IsLockedOutAsync(Email, "200.1.2.3")).Should().BeTrue();
    }

    /// <summary>
    /// R23-C1: a janela é FIXA a partir da primeira falha. A versão anterior regravava a chave a
    /// cada falha com expiração relativa a agora — quem insistisse mantinha a trava para sempre.
    /// </summary>
    [Fact]
    public async Task Janela_NaoDesliza_ComFalhasNovas()
    {
        await Falhar(LoginAttemptPolicy.MaxAttemptsPerClient, "1.1.1.1");

        _agora += LoginAttemptPolicy.Window - TimeSpan.FromMinutes(1);
        await Falhar(1, "1.1.1.1"); // insistir no último minuto
        (await _sut.IsLockedOutAsync(Email, "1.1.1.1")).Should().BeTrue();

        _agora += TimeSpan.FromMinutes(2); // passou a janela contada da 1ª falha
        (await _sut.IsLockedOutAsync(Email, "1.1.1.1")).Should().BeFalse();
    }

    [Fact]
    public async Task Reset_ZeraOsDoisNiveis()
    {
        await Falhar(LoginAttemptPolicy.MaxAttemptsPerClient, "1.1.1.1");
        await _sut.ResetAsync(Email, "1.1.1.1");
        (await _sut.IsLockedOutAsync(Email, "1.1.1.1")).Should().BeFalse();
    }

    [Fact]
    public async Task EmailENormalizado()
    {
        await Falhar(LoginAttemptPolicy.MaxAttemptsPerClient, "1.1.1.1");
        (await _sut.IsLockedOutAsync("  VITIMA@test.COM ", "1.1.1.1")).Should().BeTrue();
    }

    [Fact]
    public async Task ContadoresVencidos_SaoVarridos_MemoriaNaoCrescePraSempre()
    {
        // Um atacante variando e-mail e IP cria uma chave nova por tentativa.
        for (int i = 0; i < InMemoryLoginAttemptTracker.SweepEvery - 1; i++)
            await _sut.RegisterFailureAsync($"alvo{i}@test.com", $"10.0.0.{i % 250}");
        _sut.TrackedKeys.Should().BeGreaterThan(InMemoryLoginAttemptTracker.SweepEvery);

        // Janela vencida: a próxima falha que dispara a varredura leva todas as antigas embora.
        _agora = _agora + LoginAttemptPolicy.Window;
        await _sut.RegisterFailureAsync(Email, "9.9.9.9");

        _sut.TrackedKeys.Should().Be(2, "só sobram os dois contadores da falha que acabou de acontecer");
    }
}
