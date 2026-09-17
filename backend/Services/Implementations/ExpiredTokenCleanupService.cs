using HomeSync.Api.Repositories;
using Microsoft.EntityFrameworkCore;

namespace HomeSync.Api.Services.Implementations;

/// <summary>
/// Expurgo periódico de tokens mortos.
///
/// R22-B7: nada apagava <c>RefreshToken</c> nem <c>PasswordResetToken</c>. Cada login e cada
/// rotação inseriam uma linha nova e a antiga ficava para sempre marcada como revogada — a tabela
/// só crescia, e toda validação de refresh faz <c>FindOneAsync(rt =&gt; rt.Token == hash)</c> em
/// cima dela. Além do custo, guardar hash de token revogado é reter credencial sem motivo.
///
/// Mantém uma folga após a revogação para que a detecção de reuso (R17-B3) ainda enxergue o
/// token recém-rotacionado e consiga revogar a cadeia — apagar na hora cegaria essa defesa.
/// </summary>
public class ExpiredTokenCleanupService : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(6);

    /// <summary>Janela em que um token revogado ainda é guardado para detecção de reuso.</summary>
    private static readonly TimeSpan RevokedRetention = TimeSpan.FromDays(7);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ExpiredTokenCleanupService> _logger;

    public ExpiredTokenCleanupService(IServiceScopeFactory scopeFactory, ILogger<ExpiredTokenCleanupService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Primeira passada logo no start (bases antigas já sobem com acúmulo), depois a cada Interval.
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await PurgeAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                // Limpeza é best-effort: falhar aqui nunca pode derrubar a aplicação.
                _logger.LogWarning(ex, "Falha ao expurgar tokens expirados. Nova tentativa no próximo ciclo.");
            }

            try
            {
                await Task.Delay(Interval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private async Task PurgeAsync(CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var now = DateTime.UtcNow;
        var revokedCutoff = now - RevokedRetention;

        var refreshRemoved = await db.RefreshTokens
            .Where(rt => rt.ExpiresAt < now || (rt.IsRevoked && rt.CreatedAt < revokedCutoff))
            .ExecuteDeleteAsync(cancellationToken);

        var resetRemoved = await db.PasswordResetTokens
            .Where(t => t.ExpiresAt < now || t.Used)
            .ExecuteDeleteAsync(cancellationToken);

        if (refreshRemoved > 0 || resetRemoved > 0)
        {
            _logger.LogInformation(
                "Expurgo de tokens: {RefreshRemoved} refresh token(s) e {ResetRemoved} token(s) de redefinição removidos.",
                refreshRemoved, resetRemoved);
        }
    }
}
