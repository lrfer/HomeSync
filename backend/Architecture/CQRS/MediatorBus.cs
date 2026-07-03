using System;
using System.Threading;
using System.Threading.Tasks;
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

    public MediatorBus(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
    }

    public async Task SendAsync<TCommand>(TCommand command, CancellationToken cancellationToken = default) where TCommand : ICommand
    {
        var unitOfWork = _serviceProvider.GetRequiredService<IUnitOfWork>();
        var scopedDispatcher = _serviceProvider.GetService<HomeSync.Api.Architecture.Events.IDomainEventDispatcher>() as HomeSync.Api.Architecture.Events.ScopedDomainEventDispatcher;
        var backgroundChannel = _serviceProvider.GetService<HomeSync.Api.Architecture.Events.IBackgroundEventChannel>();

        await unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            scopedDispatcher?.Clear();
            var handler = _serviceProvider.GetRequiredService<ICommandHandler<TCommand>>();
            await handler.HandleAsync(command, cancellationToken);
            await unitOfWork.CommitAsync(cancellationToken);

            if (scopedDispatcher != null && backgroundChannel != null)
            {
                foreach (var evt in scopedDispatcher.Flush())
                {
                    backgroundChannel.TryWrite(evt);
                }
            }
        }, cancellationToken);
    }

    public async Task<TResult> SendAsync<TResult>(ICommand<TResult> command, CancellationToken cancellationToken = default)
    {
        var unitOfWork = _serviceProvider.GetRequiredService<IUnitOfWork>();
        var scopedDispatcher = _serviceProvider.GetService<HomeSync.Api.Architecture.Events.IDomainEventDispatcher>() as HomeSync.Api.Architecture.Events.ScopedDomainEventDispatcher;
        var backgroundChannel = _serviceProvider.GetService<HomeSync.Api.Architecture.Events.IBackgroundEventChannel>();

        return await unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            scopedDispatcher?.Clear();
            var commandType = command.GetType();
            var handlerType = typeof(ICommandHandler<,>).MakeGenericType(commandType, typeof(TResult));
            var handler = _serviceProvider.GetRequiredService(handlerType);

            var method = handlerType.GetMethod("HandleAsync");
            if (method == null) throw new InvalidOperationException($"Método HandleAsync não encontrado para {handlerType.Name}");

            var result = await (Task<TResult>)method.Invoke(handler, new object[] { command, cancellationToken })!;
            await unitOfWork.CommitAsync(cancellationToken);

            if (scopedDispatcher != null && backgroundChannel != null)
            {
                foreach (var evt in scopedDispatcher.Flush())
                {
                    backgroundChannel.TryWrite(evt);
                }
            }
            return result;
        }, cancellationToken);
    }

    public async Task<TResult> QueryAsync<TResult>(IQuery<TResult> query, CancellationToken cancellationToken = default)
    {
        var queryType = query.GetType();
        var handlerType = typeof(IQueryHandler<,>).MakeGenericType(queryType, typeof(TResult));
        var handler = _serviceProvider.GetRequiredService(handlerType);

        var method = handlerType.GetMethod("HandleAsync");
        if (method == null) throw new InvalidOperationException($"Método HandleAsync não encontrado para {handlerType.Name}");

        return await (Task<TResult>)method.Invoke(handler, new object[] { query, cancellationToken })!;
    }
}
