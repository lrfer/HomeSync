using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.DTOs.Responses;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;
using Microsoft.Extensions.Caching.Distributed;
using System.Text.Json;
using OtpNet;

namespace HomeSync.Api.Features.Auth;

// --- Commands ---

/// <summary>
/// Segunda etapa do login: valida o pending token de cache e o código TOTP.
/// Retorna o User autenticado para o controller emitir JWT (igual ao fluxo Login normal).
/// </summary>
public record VerifyTotpCommand(string PendingToken, string TotpCode, string? ClientIp = null) : ICommand<User?>;

/// <summary>Gera um novo segredo TOTP e armazena temporariamente no cache para confirmação.</summary>
public record SetupTwoFactorCommand(string UserId) : ICommand<TwoFactorSetupDto>;

/// <summary>Confirma o código TOTP contra o segredo pendente e persiste o 2FA no usuário.</summary>
public record ConfirmTwoFactorCommand(string UserId, string TotpCode) : ICommand<bool>;

/// <summary>Desativa o 2FA limpando TwoFactorSecret do usuário.</summary>
public record DisableTwoFactorCommand(string UserId) : ICommand;

// --- Handlers ---

public class VerifyTotpCommandHandler : ICommandHandler<VerifyTotpCommand, User?>
{
    /// <summary>
    /// Códigos errados tolerados por token pendente. Esgotou, o token morre e é preciso digitar a
    /// senha de novo — o que, por sua vez, passa pelo lockout da conta.
    /// </summary>
    public const int MaxAttemptsPerPendingToken = 5;

    private readonly IRepository<User> _userRepository;
    private readonly IDistributedCache _cache;
    private readonly ITotpSecretProtector _secretProtector;
    private readonly Services.ILoginAttemptTracker _loginAttempts;

    public VerifyTotpCommandHandler(
        IRepository<User> userRepository,
        IDistributedCache cache,
        ITotpSecretProtector secretProtector,
        Services.ILoginAttemptTracker loginAttempts)
    {
        _userRepository = userRepository;
        _cache = cache;
        _secretProtector = secretProtector;
        _loginAttempts = loginAttempts;
    }

    /// <summary>
    /// R23-S2: antes não havia limite nenhum por conta. O token pendente valia 5 minutos e só o
    /// rate limit por IP segurava os chutes; quem já tinha a senha refazia o login, pegava outro
    /// token e continuava — e como o login bem-sucedido ZERAVA o lockout, nunca acumulava falha.
    /// Agora cada código errado conta no lockout da conta (mesmos contadores da senha) e queima o
    /// token pendente depois de <see cref="MaxAttemptsPerPendingToken"/> tentativas.
    /// </summary>
    public async Task<User?> HandleAsync(VerifyTotpCommand command, CancellationToken cancellationToken = default)
    {
        var cacheKey = Models.CacheKeys.GetTotpPendingKey(command.PendingToken);
        var userId = await _cache.GetStringAsync(cacheKey);
        if (string.IsNullOrEmpty(userId))
            return null;

        var user = await _userRepository.GetByIdAsync(userId, cancellationToken);
        if (user == null || string.IsNullOrEmpty(user.TwoFactorSecret))
            return null;

        if (await _loginAttempts.IsLockedOutAsync(user.Email, command.ClientIp, cancellationToken))
        {
            await _cache.RemoveAsync(cacheKey);
            throw new Exceptions.TooManyRequestsException("error.tooManyLoginAttempts");
        }

        string plainSecret;
        try { plainSecret = _secretProtector.Unprotect(user.TwoFactorSecret); }
        catch { return null; } // segredo corrompido ou não migrado

        var totp = new Totp(Base32Encoding.ToBytes(plainSecret));
        bool valid = totp.VerifyTotp(DateTime.UtcNow, command.TotpCode, out long timeStep,
            new VerificationWindow(previous: 1, future: 1));

        // R24-S1: código já usado não vale de novo. A janela de ±1 passo deixava o MESMO código
        // aceito por até 90 s — quem o visse (ombro, gravação de tela) entrava logo depois.
        if (valid && await TotpReplayGuard.WasUsedAsync(_cache, user.Id!, timeStep))
        {
            valid = false;
        }

        if (!valid)
        {
            await _loginAttempts.RegisterFailureAsync(user.Email, command.ClientIp, cancellationToken);
            await RegisterPendingTokenFailureAsync(command.PendingToken, cacheKey);
            return null;
        }

        await TotpReplayGuard.MarkUsedAsync(_cache, user.Id!, timeStep);
        await _cache.RemoveAsync(cacheKey);
        await _cache.RemoveAsync(Models.CacheKeys.GetTotpAttemptsKey(command.PendingToken));
        // Autenticação completa (senha + código): só aqui o contador da conta volta a zero.
        await _loginAttempts.ResetAsync(user.Email, command.ClientIp, cancellationToken);
        return user;
    }

    private async Task RegisterPendingTokenFailureAsync(string pendingToken, string pendingKey)
    {
        var attemptsKey = Models.CacheKeys.GetTotpAttemptsKey(pendingToken);
        var raw = await _cache.GetStringAsync(attemptsKey);
        var attempts = (int.TryParse(raw, out var n) ? n : 0) + 1;

        if (attempts >= MaxAttemptsPerPendingToken)
        {
            // Queima o token. Sem incremento atômico aqui de propósito: o limite que importa é
            // o da conta (atômico no Redis); este só encurta a vida de um token já exposto.
            await _cache.RemoveAsync(pendingKey);
            await _cache.RemoveAsync(attemptsKey);
            return;
        }

        await _cache.SetStringAsync(attemptsKey, attempts.ToString(),
            new DistributedCacheEntryOptions().SetAbsoluteExpiration(TimeSpan.FromMinutes(5)));
    }
}

/// <summary>
/// Guarda o último passo de tempo TOTP aceito por usuário e recusa passos iguais ou anteriores.
/// Leitura e escrita não são atômicas (IDistributedCache não tem compare-and-set): duas requisições
/// SIMULTÂNEAS com o mesmo código ainda podem passar — mas cada uma precisa de um token pendente,
/// que só sai de um login com senha, e cada código conta no lockout.
/// </summary>
public static class TotpReplayGuard
{
    // Cobre a janela inteira de aceitação (passo anterior + atual + seguinte) com folga.
    private static readonly TimeSpan Retention = TimeSpan.FromMinutes(3);

    public static async Task<bool> WasUsedAsync(IDistributedCache cache, string userId, long timeStep)
    {
        var raw = await cache.GetStringAsync(Models.CacheKeys.GetTotpLastStepKey(userId));
        return long.TryParse(raw, out var lastStep) && timeStep <= lastStep;
    }

    public static Task MarkUsedAsync(IDistributedCache cache, string userId, long timeStep) =>
        cache.SetStringAsync(Models.CacheKeys.GetTotpLastStepKey(userId), timeStep.ToString(),
            new DistributedCacheEntryOptions().SetAbsoluteExpiration(Retention));
}

public class SetupTwoFactorCommandHandler : ICommandHandler<SetupTwoFactorCommand, TwoFactorSetupDto>
{
    private readonly IRepository<User> _userRepository;
    private readonly IDistributedCache _cache;
    private readonly ITotpSecretProtector _secretProtector;

    public SetupTwoFactorCommandHandler(IRepository<User> userRepository, IDistributedCache cache, ITotpSecretProtector secretProtector)
    {
        _userRepository = userRepository;
        _cache = cache;
        _secretProtector = secretProtector;
    }

    public async Task<TwoFactorSetupDto> HandleAsync(SetupTwoFactorCommand command, CancellationToken cancellationToken = default)
    {
        var user = await _userRepository.GetByIdAsync(command.UserId, cancellationToken)
            ?? throw new Exceptions.NotFoundException("error.userNotFound");

        var secretBytes = KeyGeneration.GenerateRandomKey(20);
        var base32Secret = Base32Encoding.ToString(secretBytes);

        // Armazena temporariamente até o usuário confirmar. Cifrado em repouso (R16-S3):
        // o segredo pendente no Redis não deve ficar em texto claro durante a janela de 10 min.
        // O valor em claro só volta ao cliente (DTO/QR) para configurar o autenticador.
        await _cache.SetStringAsync(Models.CacheKeys.GetTotpSetupKey(command.UserId), _secretProtector.Protect(base32Secret), new DistributedCacheEntryOptions().SetAbsoluteExpiration(TimeSpan.FromMinutes(10)));

        var label = Uri.EscapeDataString($"HomeSync:{user.Email}");
        var issuer = Uri.EscapeDataString("HomeSync");
        var qrUri = $"otpauth://totp/{label}?secret={base32Secret}&issuer={issuer}&algorithm=SHA1&digits=6&period=30";

        return new TwoFactorSetupDto { Secret = base32Secret, QrUri = qrUri };
    }
}

public class ConfirmTwoFactorCommandHandler : ICommandHandler<ConfirmTwoFactorCommand, bool>
{
    private readonly IRepository<User> _userRepository;
    private readonly IDistributedCache _cache;
    private readonly ITotpSecretProtector _secretProtector;

    public ConfirmTwoFactorCommandHandler(IRepository<User> userRepository, IDistributedCache cache, ITotpSecretProtector secretProtector)
    {
        _userRepository = userRepository;
        _cache = cache;
        _secretProtector = secretProtector;
    }

    public async Task<bool> HandleAsync(ConfirmTwoFactorCommand command, CancellationToken cancellationToken = default)
    {
        var cacheKey = Models.CacheKeys.GetTotpSetupKey(command.UserId);
        var pendingProtected = await _cache.GetStringAsync(cacheKey);
        if (string.IsNullOrEmpty(pendingProtected))
            return false;

        // O segredo pendente é gravado cifrado (R16-S3) → descriptografa para verificar o código.
        string pendingSecret;
        try { pendingSecret = _secretProtector.Unprotect(pendingProtected); }
        catch { return false; } // pendente corrompido/incompatível

        var totp = new Totp(Base32Encoding.ToBytes(pendingSecret));
        bool valid = totp.VerifyTotp(DateTime.UtcNow, command.TotpCode, out long timeStep,
            new VerificationWindow(previous: 1, future: 1));

        if (!valid) return false;

        var user = await _userRepository.GetByIdAsync(command.UserId, cancellationToken);
        if (user == null) return false;

        // O código que confirmou a ativação não serve para logar logo em seguida.
        await TotpReplayGuard.MarkUsedAsync(_cache, user.Id!, timeStep);

        user.TwoFactorSecret = _secretProtector.Protect(pendingSecret);
        _userRepository.Update(user.Id!, user);
        await _cache.RemoveAsync(cacheKey);

        return true;
    }
}

public class DisableTwoFactorCommandHandler : ICommandHandler<DisableTwoFactorCommand>
{
    private readonly IRepository<User> _userRepository;

    public DisableTwoFactorCommandHandler(IRepository<User> userRepository)
    {
        _userRepository = userRepository;
    }

    public async Task HandleAsync(DisableTwoFactorCommand command, CancellationToken cancellationToken = default)
    {
        var user = await _userRepository.GetByIdAsync(command.UserId, cancellationToken)
            ?? throw new Exceptions.NotFoundException("error.userNotFound");

        user.TwoFactorSecret = null;
        _userRepository.Update(user.Id!, user);
    }
}
