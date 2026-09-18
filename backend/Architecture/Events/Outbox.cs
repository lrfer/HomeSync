using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Repositories;

namespace HomeSync.Api.Architecture.Events;

/// <summary>
/// Evento de domínio persistido na MESMA transação do comando que o gerou.
///
/// R23-A2: os eventos viviam só num <c>Channel</c> em memória entre o commit e o processamento.
/// Se o processo caísse nesse intervalo, sumiam sem rastro — a baixa da despensa ao cozinhar, o
/// histórico de recompra, a auditoria. Gravados aqui, o commit do comando e a existência do
/// evento passam a ser uma coisa só: ou os dois acontecem, ou nenhum.
/// </summary>
public class OutboxMessage
{
    public Guid Id { get; set; }

    /// <summary>Nome completo do tipo do evento — resolvido contra uma lista branca na leitura.</summary>
    public string Type { get; set; } = string.Empty;

    /// <summary>Evento serializado em JSON.</summary>
    public string Payload { get; set; } = string.Empty;

    public DateTime OccurredOn { get; set; }

    /// <summary>Nulo enquanto pendente. Gravado no mesmo SaveChanges dos efeitos dos handlers.</summary>
    public DateTime? ProcessedAt { get; set; }

    /// <summary>Tentativas que falharam. Ao atingir o limite a mensagem vira dead-letter.</summary>
    public int Attempts { get; set; }

    /// <summary>
    /// Lease: enquanto no futuro, a mensagem pertence a uma réplica. Também serve de backoff —
    /// após uma falha, só volta a ser elegível depois deste instante.
    /// </summary>
    public DateTime? LockedUntil { get; set; }

    /// <summary>
    /// Dono do lease: gerado a cada reivindicação. A marca de processado só é gravada se o lease
    /// ainda for de quem processou — se ele venceu no meio e outra réplica reivindicou, os efeitos
    /// deste processamento são desfeitos em vez de aplicados duas vezes.
    /// </summary>
    public Guid? LeaseId { get; set; }

    public string? LastError { get; set; }
}

/// <summary>
/// (De)serialização dos eventos com LISTA BRANCA de tipos: só classes concretas deste assembly
/// que implementam <see cref="IDomainEvent"/>. O nome do tipo vem do banco, e carregar tipo
/// arbitrário a partir de dado persistido é um vetor clássico de desserialização insegura.
/// </summary>
public static class OutboxSerializer
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.General);

    private static readonly Lazy<IReadOnlyDictionary<string, Type>> KnownTypes = new(() =>
        typeof(OutboxSerializer).Assembly.GetTypes()
            .Where(t => !t.IsAbstract && !t.IsInterface && typeof(IDomainEvent).IsAssignableFrom(t))
            .ToDictionary(t => t.FullName!, t => t));

    public static IReadOnlyCollection<Type> EventTypes => KnownTypes.Value.Values.ToList();

    public static OutboxMessage ToMessage(IDomainEvent domainEvent) => new()
    {
        Id = Guid.NewGuid(),
        Type = domainEvent.GetType().FullName!,
        Payload = JsonSerializer.Serialize(domainEvent, domainEvent.GetType(), Options),
        OccurredOn = domainEvent.OccurredOn,
    };

    public static IDomainEvent Deserialize(OutboxMessage message)
    {
        if (!KnownTypes.Value.TryGetValue(message.Type, out var type))
        {
            throw new InvalidOperationException($"Tipo de evento desconhecido no outbox: '{message.Type}'.");
        }

        return (IDomainEvent)(JsonSerializer.Deserialize(message.Payload, type, Options)
            ?? throw new InvalidOperationException($"Payload vazio para o evento '{message.Type}'."));
    }
}

/// <summary>Grava eventos no outbox dentro da transação corrente (não commita).</summary>
public interface IOutboxWriter
{
    void Add(IReadOnlyList<IDomainEvent> events);
}

public class EfOutboxWriter : IOutboxWriter
{
    private readonly AppDbContext _context;

    public EfOutboxWriter(AppDbContext context)
    {
        _context = context;
    }

    public void Add(IReadOnlyList<IDomainEvent> events)
    {
        foreach (var domainEvent in events)
        {
            _context.OutboxMessages.Add(OutboxSerializer.ToMessage(domainEvent));
        }
    }
}

/// <summary>
/// Acorda o processador logo após um commit, em vez de esperar o próximo ciclo de polling.
/// É só um atalho de latência: a verdade está na tabela. Por processo — outras réplicas pegam a
/// mensagem pelo polling.
/// </summary>
public interface IOutboxSignal
{
    void Notify();
    Task WaitAsync(TimeSpan timeout, CancellationToken cancellationToken);
}

public class OutboxSignal : IOutboxSignal
{
    private readonly SemaphoreSlim _semaphore = new(0, 1);

    public void Notify()
    {
        // Contador máximo 1: várias notificações seguidas acordam o processador uma vez só.
        try { _semaphore.Release(); }
        catch (SemaphoreFullException) { /* já havia um aviso pendente */ }
    }

    public async Task WaitAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        await _semaphore.WaitAsync(timeout, cancellationToken);
    }
}
