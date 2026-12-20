using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Architecture.Events;
using Microsoft.Extensions.DependencyInjection;

namespace HomeSync.Api.Architecture.CQRS;

public interface IMediatorBus
{
    Task SendAsync<TCommand>(TCommand command, CancellationToken cancellationToken = default) where TCommand : ICommand;
    Task<TResult> SendAsync<TResult>(ICommand<TResult> command, CancellationToken cancellationToken = default);
    Task<TResult> QueryAsync<TResult>(IQuery<TResult> query, CancellationToken cancellationToken = default);
}

public class MediatorBus : IMediatorBus
{
    private readonly IServiceProvider _serviceProvider;

    // R19-C2: invocadores compilados por tipo de mensagem — antes cada dispatch fazia
    // GetMethod("HandleAsync") + Invoke por reflexão a cada request.
    private static readonly ConcurrentDictionary<Type, Func<object, object, CancellationToken, Task>> _invokerCache = new();

    public MediatorBus(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
    }

    private static Func<object, object, CancellationToken, Task> GetInvoker(Type messageType, Type handlerInterfaceType)
    {
        return _invokerCache.GetOrAdd(messageType, _ =>
        {
            var method = handlerInterfaceType.GetMethod("HandleAsync")
                ?? throw new InvalidOperationException($"Método HandleAsync não encontrado para {handlerInterfaceType.Name}");

            var handlerParam = Expression.Parameter(typeof(object), "handler");
            var messageParam = Expression.Parameter(typeof(object), "message");
            var ctParam = Expression.Parameter(typeof(CancellationToken), "ct");
            var call = Expression.Call(
                Expression.Convert(handlerParam, handlerInterfaceType),
                method,
                Expression.Convert(messageParam, messageType),
                ctParam);

            return Expression.Lambda<Func<object, object, CancellationToken, Task>>(call, handlerParam, messageParam, ctParam).Compile();
        });
    }

    public async Task SendAsync<TCommand>(TCommand command, CancellationToken cancellationToken = default) where TCommand : ICommand
    {
        await ExecuteCommandAsync(async () =>
        {
            var handler = _serviceProvider.GetRequiredService<ICommandHandler<TCommand>>();
            await handler.HandleAsync(command, cancellationToken);
            return true;
        }, cancellationToken);
    }

    public async Task<TResult> SendAsync<TResult>(ICommand<TResult> command, CancellationToken cancellationToken = default)
    {
        return await ExecuteCommandAsync(async () =>
        {
            var commandType = command.GetType();
            var handlerType = typeof(ICommandHandler<,>).MakeGenericType(commandType, typeof(TResult));
            var handler = _serviceProvider.GetRequiredService(handlerType);
            var invoker = GetInvoker(commandType, handlerType);
            return await (Task<TResult>)invoker(handler, command, cancellationToken);
        }, cancellationToken);
    }

    /// <summary>
    /// Pipeline compartilhado de comandos: transação + SaveChanges + eventos de domínio.
    ///
    /// R23-A2: os eventos vão para o OUTBOX dentro da transação do comando mais externo, no mesmo
    /// SaveChanges do estado. Isso preserva a garantia do R19-A4 por outro caminho — ninguém
    /// processa evento de dado não commitado, porque a linha do outbox só fica visível no commit,
    /// e se o commit falha ela é desfeita junto — e acrescenta a que faltava: o evento não se perde
    /// se o processo cair logo depois do commit (antes ele vivia só num Channel em memória).
    ///
    /// Comandos aninhados deixam os eventos acumulados para o nível externo gravar — o Clear()
    /// aninhado não apaga eventos do comando externo (armadilha registrada no R17-B4).
    /// </summary>
    /// <summary>
    /// R25-B1: dois comandos concorrentes podem criar A MESMA linha única (duas pessoas da casa
    /// adicionando item com a mesma tag nova, ao mesmo tempo): os dois leem "não existe" e os dois
    /// inserem. O índice único recusa o segundo e isso chegava ao usuário como 500.
    ///
    /// A transação perdedora foi inteiramente desfeita, então repetir o comando é seguro — e na
    /// segunda leitura a linha da outra requisição já está lá. Uma tentativa extra só: se falhar de
    /// novo, não é corrida, é conflito real.
    /// </summary>
    private const int TentativasExtrasPorColisaoUnica = 1;

    private async Task<TResult> ExecuteCommandAsync<TResult>(Func<Task<TResult>> handlerAction, CancellationToken cancellationToken)
    {
        for (int tentativa = 0; ; tentativa++)
        {
            try
            {
                return await ExecuteCommandOnceAsync(handlerAction, cancellationToken);
            }
            catch (Exception ex) when (tentativa < TentativasExtrasPorColisaoUnica
                                       && UniqueViolation.Matches(ex)
                                       && !_serviceProvider.GetRequiredService<IUnitOfWork>().HasActiveTransaction)
            {
                // Comando aninhado não repete sozinho: quem repete é o mais externo, dono da transação.
                foreach (var resettable in _serviceProvider.GetServices<IScopedStateReset>())
                {
                    resettable.ResetScopedState();
                }
                (_serviceProvider.GetService<IDomainEventDispatcher>() as ScopedDomainEventDispatcher)?.Clear();
            }
        }
    }

    private async Task<TResult> ExecuteCommandOnceAsync<TResult>(Func<Task<TResult>> handlerAction, CancellationToken cancellationToken)
    {
        var unitOfWork = _serviceProvider.GetRequiredService<IUnitOfWork>();
        var scopedDispatcher = _serviceProvider.GetService<IDomainEventDispatcher>() as ScopedDomainEventDispatcher;
        var outbox = _serviceProvider.GetService<IOutboxWriter>();

        bool isNested = unitOfWork.HasActiveTransaction;
        if (!isNested)
        {
            scopedDispatcher?.Clear();
        }

        bool wroteEvents = false;
        var result = await unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            var handlerResult = await handlerAction();

            if (!isNested && scopedDispatcher != null && outbox != null)
            {
                var events = scopedDispatcher.Flush();
                if (events.Count > 0)
                {
                    outbox.Add(events);
                    wroteEvents = true;
                }
            }

            await unitOfWork.CommitAsync(cancellationToken);
            return handlerResult;
        }, cancellationToken);

        // Commit feito: acorda o processador agora, em vez de esperar o próximo ciclo de polling.
        if (wroteEvents)
        {
            _serviceProvider.GetService<IOutboxSignal>()?.Notify();
        }

        return result;
    }

    public async Task<TResult> QueryAsync<TResult>(IQuery<TResult> query, CancellationToken cancellationToken = default)
    {
        var queryType = query.GetType();
        var handlerType = typeof(IQueryHandler<,>).MakeGenericType(queryType, typeof(TResult));
        var handler = _serviceProvider.GetRequiredService(handlerType);
        var invoker = GetInvoker(queryType, handlerType);

        return await (Task<TResult>)invoker(handler, query, cancellationToken);
    }
}
