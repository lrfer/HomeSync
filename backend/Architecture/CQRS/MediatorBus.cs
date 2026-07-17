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
    /// Pipeline compartilhado de comandos: transação + SaveChanges + publicação de eventos.
    /// R19-A4: os eventos de domínio são coletados dentro da transação mas publicados no canal
    /// de background SOMENTE APÓS o commit real — antes, um consumidor podia processar um evento
    /// de dados ainda não commitados (ou de uma transação que falhou no commit).
    /// Comandos aninhados (transação externa ainda aberta) deixam os eventos acumulados no
    /// dispatcher para o nível externo publicar — o Clear() aninhado não apaga mais eventos
    /// do comando externo (armadilha latente registrada no R17-B4).
    /// </summary>
    private async Task<TResult> ExecuteCommandAsync<TResult>(Func<Task<TResult>> handlerAction, CancellationToken cancellationToken)
    {
        var unitOfWork = _serviceProvider.GetRequiredService<IUnitOfWork>();
        var scopedDispatcher = _serviceProvider.GetService<IDomainEventDispatcher>() as ScopedDomainEventDispatcher;
        var backgroundChannel = _serviceProvider.GetService<IBackgroundEventChannel>();

        bool isNested = unitOfWork.HasActiveTransaction;
        if (!isNested)
        {
            scopedDispatcher?.Clear();
        }

        var result = await unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            var handlerResult = await handlerAction();
            await unitOfWork.CommitAsync(cancellationToken);
            return handlerResult;
        }, cancellationToken);

        // Aqui a transação externa já commitou (ou nunca existiu commit aninhado a esperar).
        if (!isNested && scopedDispatcher != null && backgroundChannel != null)
        {
            foreach (var evt in scopedDispatcher.Flush())
            {
                backgroundChannel.TryWrite(evt);
            }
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
