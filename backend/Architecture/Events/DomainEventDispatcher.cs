using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace HomeSync.Api.Architecture.Events;

public interface IDomainEventDispatcher
{
    void Publish(IDomainEvent domainEvent);
}

public interface IDomainEventHandler<in TEvent> where TEvent : IDomainEvent
{
    Task HandleAsync(TEvent domainEvent, CancellationToken cancellationToken = default);
}

/// <summary>
/// Acumula os eventos publicados pelos handlers de comando durante a requisição. O MediatorBus os
/// descarrega no outbox, dentro da transação do comando mais externo.
/// </summary>
public class ScopedDomainEventDispatcher : IDomainEventDispatcher
{
    private readonly List<IDomainEvent> _events = new();

    public void Publish(IDomainEvent domainEvent)
    {
        if (domainEvent == null) return;
        _events.Add(domainEvent);
    }

    public void Clear()
    {
        _events.Clear();
    }

    public IReadOnlyList<IDomainEvent> Flush()
    {
        var copy = _events.ToArray();
        _events.Clear();
        return copy;
    }
}

/// <summary>
/// Processa o outbox: lê eventos pendentes, roda os handlers e marca a mensagem como processada
/// no MESMO SaveChanges dos efeitos — ou tudo persiste, ou nada.
///
/// R23-A2: substitui o BackgroundEventProcessor, que consumia um Channel em memória. Diferenças:
/// <list type="bullet">
///   <item>Evento sobrevive a queda do processo (está no banco desde o commit do comando).</item>
///   <item>Réplicas não processam a mesma mensagem: reivindicação com <c>FOR UPDATE SKIP LOCKED</c>
///         e lease (<see cref="OutboxMessage.LockedUntil"/>).</item>
///   <item>Falha de UM handler reprocessa a mensagem inteira. Antes os handlers que tinham dado
///         certo commitavam e o que falhou se perdia — metade do efeito de um evento.</item>
///   <item>Após <see cref="MaxAttempts"/> falhas a mensagem vira dead-letter, com o erro gravado
///         em <see cref="OutboxMessage.LastError"/> para diagnóstico, em vez de só um log.</item>
/// </list>
/// Garantia: pelo menos uma vez. Um handler pode rodar de novo se o commit falhar depois dele —
/// mas como os efeitos dele não foram commitados, rodar de novo é seguro. Handler mais lento que o
/// lease também não duplica efeito: a marca de processado exige o MESMO <see cref="OutboxMessage.LeaseId"/>
/// da reivindicação, e sem ela a transação inteira (efeitos incluídos) é desfeita.
/// </summary>
public class OutboxProcessor : BackgroundService
{
    public const int MaxAttempts = 5;
    private const int BatchSize = 20;
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan Lease = TimeSpan.FromSeconds(60);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IOutboxSignal _signal;
    private readonly ILogger<OutboxProcessor> _logger;

    public OutboxProcessor(IServiceScopeFactory scopeFactory, IOutboxSignal signal, ILogger<OutboxProcessor> logger)
    {
        _scopeFactory = scopeFactory;
        _signal = signal;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Processador do outbox de eventos de domínio iniciado.");

        while (!stoppingToken.IsCancellationRequested)
        {
            int processed = 0;
            try
            {
                processed = await ProcessBatchAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                // Banco fora do ar, por exemplo. Nada se perde: as mensagens seguem na tabela.
                _logger.LogWarning(ex, "Falha ao ler o outbox; nova tentativa no próximo ciclo.");
            }

            // Lote cheio → pode haver mais: segue sem esperar. Vazio → espera um aviso de commit
            // ou o polling (que é o que pega mensagens gravadas por outras réplicas).
            if (processed < BatchSize)
            {
                try { await _signal.WaitAsync(PollInterval, stoppingToken); }
                catch (OperationCanceledException) { break; }
            }
        }
    }

    /// <summary>Reivindica e processa um lote. Público para os testes de integração.</summary>
    public async Task<int> ProcessBatchAsync(CancellationToken cancellationToken)
    {
        var leaseId = Guid.NewGuid();
        var ids = await ClaimBatchAsync(leaseId, cancellationToken);
        foreach (var id in ids)
        {
            await ProcessMessageAsync(id, leaseId, cancellationToken);
        }
        return ids.Count;
    }

    private async Task<List<Guid>> ClaimBatchAsync(Guid leaseId, CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = DateTime.UtcNow;

        // UPDATE ... RETURNING com SKIP LOCKED: atômico entre réplicas. Duas instâncias rodando
        // ao mesmo tempo recebem conjuntos disjuntos; mensagem com lease vencido (réplica que
        // morreu no meio) volta a ser elegível.
        const string sql = """
            UPDATE "OutboxMessages" SET "LockedUntil" = @leaseUntil, "LeaseId" = @leaseId
            WHERE "Id" IN (
                SELECT "Id" FROM "OutboxMessages"
                WHERE "ProcessedAt" IS NULL
                  AND "Attempts" < @maxAttempts
                  AND ("LockedUntil" IS NULL OR "LockedUntil" < @now)
                ORDER BY "OccurredOn"
                LIMIT @batch
                FOR UPDATE SKIP LOCKED)
            RETURNING "Id"
            """;

        var ids = new List<Guid>();
        await db.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            await using var command = db.Database.GetDbConnection().CreateCommand();
            command.CommandText = sql;
            AddParameter(command, "@leaseUntil", now + Lease);
            AddParameter(command, "@leaseId", leaseId);
            AddParameter(command, "@maxAttempts", MaxAttempts);
            AddParameter(command, "@now", now);
            AddParameter(command, "@batch", BatchSize);

            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                ids.Add(reader.GetGuid(0));
            }
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
        return ids;
    }

    private static void AddParameter(DbCommand command, string name, object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }

    private async Task ProcessMessageAsync(Guid id, Guid leaseId, CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var message = await db.OutboxMessages.AsNoTracking().SingleOrDefaultAsync(m => m.Id == id, cancellationToken);
        if (message == null || message.ProcessedAt != null || message.LeaseId != leaseId) return;

        IDomainEvent domainEvent;
        try
        {
            domainEvent = OutboxSerializer.Deserialize(message);
        }
        catch (Exception ex)
        {
            // Payload ilegível não melhora com retry: vai direto para dead-letter.
            await MarkFailedAsync(id, leaseId, ex, permanent: true);
            return;
        }

        try
        {
            // Uma transação só: os efeitos dos handlers e a marca de processado.
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

            await DispatchToHandlersAsync(scope.ServiceProvider, domainEvent, cancellationToken);
            var unitOfWork = scope.ServiceProvider.GetRequiredService<CQRS.IUnitOfWork>();
            await unitOfWork.CommitAsync(cancellationToken);

            // Condicional ao lease: o UPDATE trava a linha, então duas réplicas nunca marcam a mesma
            // mensagem. Se o lease venceu e outra reivindicou, nada é commitado daqui.
            var marked = await db.OutboxMessages
                .Where(m => m.Id == id && m.LeaseId == leaseId && m.ProcessedAt == null)
                .ExecuteUpdateAsync(u => u
                    .SetProperty(m => m.ProcessedAt, DateTime.UtcNow)
                    .SetProperty(m => m.LockedUntil, (DateTime?)null)
                    .SetProperty(m => m.LeaseId, (Guid?)null)
                    .SetProperty(m => m.LastError, (string?)null), cancellationToken);

            if (marked == 0)
            {
                await transaction.RollbackAsync(CancellationToken.None);
                _logger.LogWarning("Lease do evento {EventType} ({Id}) perdido durante o processamento; efeitos desfeitos.",
                    domainEvent.GetType().Name, id);
                return;
            }

            await transaction.CommitAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Desligamento no meio: não conta como falha. O lease vence e outra execução pega.
            return;
        }
        catch (Exception ex)
        {
            await MarkFailedAsync(id, leaseId, ex, permanent: false);
            return;
        }

        // Só DEPOIS do commit: um broadcast "PantryUpdated" antes disso faria o cliente
        // recarregar dados ainda não gravados.
        var postCommit = scope.ServiceProvider.GetService<IPostCommitQueue>();
        if (postCommit != null)
        {
            try { await postCommit.DrainAsync(); }
            catch (Exception ex) { _logger.LogWarning(ex, "Falha em ação pós-commit do evento {EventType}", domainEvent.GetType().Name); }
        }
    }

    private static async Task DispatchToHandlersAsync(IServiceProvider services, IDomainEvent domainEvent, CancellationToken cancellationToken)
    {
        var handlerType = typeof(IDomainEventHandler<>).MakeGenericType(domainEvent.GetType());
        var method = handlerType.GetMethod(nameof(IDomainEventHandler<IDomainEvent>.HandleAsync))!;

        foreach (var handler in services.GetServices(handlerType))
        {
            if (handler == null) continue;
            try
            {
                await (Task)method.Invoke(handler, new object[] { domainEvent, cancellationToken })!;
            }
            catch (TargetInvocationException tie) when (tie.InnerException != null)
            {
                // Exceção síncrona (antes do primeiro await) chega embrulhada pelo Invoke.
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(tie.InnerException).Throw();
            }
        }
    }

    /// <summary>
    /// Registra a falha num escopo NOVO: o DbContext do processamento está com as mudanças dos
    /// handlers pela metade, e reaproveitá-lo gravaria justamente o que deveria ser descartado.
    /// </summary>
    private async Task MarkFailedAsync(Guid id, Guid leaseId, Exception error, bool permanent)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var message = await db.OutboxMessages.FindAsync(id);
            // Lease perdido: a falha é de uma execução que já não vale; quem reivindicou decide.
            if (message == null || message.LeaseId != leaseId) return;

            message.LeaseId = null;
            message.Attempts = permanent ? MaxAttempts : message.Attempts + 1;
            message.LastError = Truncate(error.ToString(), 4000);
            // Backoff exponencial: 2s, 4s, 8s, 16s... reaproveitando o lease como "não antes de".
            message.LockedUntil = DateTime.UtcNow + TimeSpan.FromSeconds(Math.Pow(2, message.Attempts));
            await db.SaveChangesAsync();

            if (message.Attempts >= MaxAttempts)
            {
                _logger.LogError(error, "Evento {EventType} ({Id}) virou dead-letter após {Attempts} tentativa(s).",
                    message.Type, id, message.Attempts);
            }
            else
            {
                _logger.LogWarning(error, "Evento {EventType} ({Id}) falhou (tentativa {Attempt}/{Max}); será reprocessado.",
                    message.Type, id, message.Attempts, MaxAttempts);
            }
        }
        catch (Exception ex)
        {
            // Nem registrar a falha deu certo (banco fora). O lease vence e a mensagem volta sozinha.
            _logger.LogError(ex, "Não foi possível registrar a falha do evento {Id} no outbox.", id);
        }
    }

    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max];
}
