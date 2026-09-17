using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace HomeSync.Api.Architecture.Events;

/// <summary>
/// Ações que só podem rodar DEPOIS do commit do escopo atual (ex.: broadcast SignalR avisando
/// que a despensa mudou). Um handler de evento de domínio roda ANTES do commit único do
/// <see cref="BackgroundEventProcessor"/>; se ele mandasse o broadcast direto, o cliente
/// recarregaria a despensa ainda sem a baixa.
/// </summary>
public interface IPostCommitQueue
{
    void Enqueue(Func<Task> action);

    /// <summary>Executa e esvazia a fila. Chamado pelo processador após o commit bem-sucedido.</summary>
    Task DrainAsync();
}

public class PostCommitQueue : IPostCommitQueue
{
    private readonly List<Func<Task>> _actions = new();

    public void Enqueue(Func<Task> action)
    {
        if (action != null) _actions.Add(action);
    }

    public async Task DrainAsync()
    {
        var pending = _actions.ToArray();
        _actions.Clear();
        foreach (var action in pending)
        {
            await action();
        }
    }
}
