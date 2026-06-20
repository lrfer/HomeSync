using System;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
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

public class DomainEventDispatcher : BackgroundService, IDomainEventDispatcher
{
    private readonly Channel<IDomainEvent> _eventChannel;
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<DomainEventDispatcher> _logger;

    public DomainEventDispatcher(IServiceProvider serviceProvider, ILogger<DomainEventDispatcher> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
        _eventChannel = Channel.CreateUnbounded<IDomainEvent>(new UnboundedChannelOptions
        {
            SingleReader = true,
            SingleWriter = false
        });
    }

    public void Publish(IDomainEvent domainEvent)
    {
        if (domainEvent == null) return;
        _eventChannel.Writer.TryWrite(domainEvent);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Iniciando despachador de eventos de domínio em background...");

        await foreach (var @event in _eventChannel.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                await DispatchEventAsync(@event, stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erro fatal ao despachar evento do tipo {EventType}", @event.GetType().Name);
            }
        }
    }

    private async Task DispatchEventAsync(IDomainEvent @event, CancellationToken cancellationToken)
    {
        using var scope = _serviceProvider.CreateScope();
        var eventType = @event.GetType();
        var handlerType = typeof(IDomainEventHandler<>).MakeGenericType(eventType);
        var handlers = scope.ServiceProvider.GetServices(handlerType);

        bool executedAny = false;
        foreach (var handler in handlers)
        {
            if (handler == null) continue;
            try
            {
                var method = handlerType.GetMethod("HandleAsync");
                if (method != null)
                {
                    var task = (Task)method.Invoke(handler, new object[] { @event, cancellationToken })!;
                    await task;
                    executedAny = true;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erro executando handler {HandlerName} para evento {EventName}", handler.GetType().Name, eventType.Name);
            }
        }

        if (executedAny)
        {
            try
            {
                var unitOfWork = scope.ServiceProvider.GetRequiredService<HomeSync.Api.Architecture.CQRS.IUnitOfWork>();
                await unitOfWork.CommitAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erro ao realizar commit no UnitOfWork após despachar o evento {EventName}", eventType.Name);
            }
        }
    }
}
