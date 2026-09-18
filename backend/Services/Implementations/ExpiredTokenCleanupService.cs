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

    /// <summary>
    /// Chave do advisory lock do Postgres que serializa o expurgo entre réplicas (valor
    /// arbitrário, só precisa ser estável e exclusivo desta tarefa).
    /// </summary>
    private const long AdvisoryLockKey = 0x484F4D4553594E43; // "HOMESYNC"

    /// <summary>Quanto tempo uma mensagem JÁ PROCESSADA do outbox fica guardada.</summary>
    private static readonly TimeSpan ProcessedOutboxRetention = TimeSpan.FromDays(7);

    /// <summary>Público para os testes de integração exercitarem o expurgo sem esperar o ciclo.</summary>
    public async Task<bool> PurgeAsync(CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        // R23-A3: com várias réplicas, todas rodavam o mesmo expurgo ao mesmo tempo. Não quebrava
        // (ExecuteDelete é idempotente), mas multiplicava o trabalho. O advisory lock de transação
        // deixa uma só passar; as outras pulam este ciclo. É liberado sozinho no commit/rollback.
        var acquired = await db.Database
            .SqlQuery<bool>($"SELECT pg_try_advisory_xact_lock({AdvisoryLockKey}) AS \"Value\"")
            .SingleAsync(cancellationToken);
        if (!acquired)
        {
            return false;
        }

        var now = DateTime.UtcNow;
        var revokedCutoff = now - RevokedRetention;
        var outboxCutoff = now - ProcessedOutboxRetention;

        var refreshRemoved = await db.RefreshTokens
            .Where(rt => rt.ExpiresAt < now || (rt.IsRevoked && rt.CreatedAt < revokedCutoff))
            .ExecuteDeleteAsync(cancellationToken);

        var resetRemoved = await db.PasswordResetTokens
            .Where(t => t.ExpiresAt < now || t.Used)
            .ExecuteDeleteAsync(cancellationToken);

        // Só as PROCESSADAS. Dead-letters (nunca processadas) ficam para diagnóstico.
        var outboxRemoved = await db.OutboxMessages
            .Where(m => m.ProcessedAt != null && m.ProcessedAt < outboxCutoff)
            .ExecuteDeleteAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        if (refreshRemoved > 0 || resetRemoved > 0 || outboxRemoved > 0)
        {
            _logger.LogInformation(
                "Expurgo: {RefreshRemoved} refresh token(s), {ResetRemoved} token(s) de redefinição e {OutboxRemoved} evento(s) processado(s) do outbox.",
                refreshRemoved, resetRemoved, outboxRemoved);
        }
        return true;
    }
}
