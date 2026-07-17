namespace HomeSync.Api.Architecture.CQRS;

public interface IUnitOfWork
{
    /// <summary>
    /// True enquanto houver uma transação explícita aberta neste escopo — usado pelo
    /// MediatorBus para detectar comandos aninhados e adiar a publicação de eventos
    /// até o commit da transação EXTERNA (R19-A4).
    /// </summary>
    bool HasActiveTransaction { get; }

    Task<int> CommitAsync(CancellationToken cancellationToken = default);
    Task ExecuteInTransactionAsync(Func<Task> action, CancellationToken cancellationToken = default);
    Task<T> ExecuteInTransactionAsync<T>(Func<Task<T>> action, CancellationToken cancellationToken = default);
}
