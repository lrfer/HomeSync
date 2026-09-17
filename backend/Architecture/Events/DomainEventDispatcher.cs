using System;
using System.Collections.Generic;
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

public interface IBackgroundEventChannel
{
    void TryWrite(IDomainEvent domainEvent);
    IAsyncEnumerable<IDomainEvent> ReadAllAsync(CancellationToken cancellationToken);
    // R20-B3: leitura não-bloqueante do que ainda está no buffer, para drenar no shutdown
    // (o `ReadAllAsync(stoppingToken)` para de entregar itens quando o token é cancelado).
    bool TryRead(out IDomainEvent? domainEvent);
}

public class BackgroundEventChannel : IBackgroundEventChannel
{
    private readonly Channel<IDomainEvent> _channel;

    public BackgroundEventChannel()
    {
        _channel = Channel.CreateUnbounded<IDomainEvent>(new UnboundedChannelOptions
        {
            SingleReader = true,
            SingleWriter = false
        });
    }

    public void TryWrite(IDomainEvent domainEvent)
    {
        if (domainEvent != null)
        {
            _channel.Writer.TryWrite(domainEvent);
        }
    }

    public IAsyncEnumerable<IDomainEvent> ReadAllAsync(CancellationToken cancellationToken)
    {
        return _channel.Reader.ReadAllAsync(cancellationToken);
    }

    public bool TryRead(out IDomainEvent? domainEvent)
    {
        return _channel.Reader.TryRead(out domainEvent);
    }
}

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

public class BackgroundEventProcessor : BackgroundService
{
    private readonly IBackgroundEventChannel _eventChannel;
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<BackgroundEventProcessor> _logger;

    public BackgroundEventProcessor(IBackgroundEventChannel eventChannel, IServiceProvider serviceProvider, ILogger<BackgroundEventProcessor> logger)
    {
        _eventChannel = eventChannel;
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    private const int MaxCommitAttempts = 3;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Iniciando despachador de eventos de domínio em background...");

        try
        {
            await foreach (var @event in _eventChannel.ReadAllAsync(stoppingToken))
            {
                await SafeDispatchAsync(@event, stoppingToken);
            }
        }
        catch (OperationCanceledException)
        {
            // Shutdown normal — cai para o drain abaixo.
        }

        // R20-B3: drena os eventos ainda no buffer no shutdown (antes eram descartados quando o
        // stoppingToken cancelava o foreach → baixa de despensa/auditoria/PurchaseHistory perdida
        // sem rastro). Usa CancellationToken.None para permitir o commit durante o encerramento.
        int drained = 0;
        while (_eventChannel.TryRead(out var pending) && pending != null)
        {
            await SafeDispatchAsync(pending, CancellationToken.None);
            drained++;
        }
        if (drained > 0)
        {
            _logger.LogInformation("Drenados {Count} evento(s) de domínio pendentes no shutdown.", drained);
        }
    }

    private async Task SafeDispatchAsync(IDomainEvent @event, CancellationToken cancellationToken)
    {
        try
        {
            await DispatchEventAsync(@event, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro fatal ao despachar evento do tipo {EventType}", @event.GetType().Name);
        }
    }

    private async Task DispatchEventAsync(IDomainEvent @event, CancellationToken cancellationToken)
    {
        var eventType = @event.GetType();
        var handlerType = typeof(IDomainEventHandler<>).MakeGenericType(eventType);
        var method = handlerType.GetMethod("HandleAsync");

        // R20-B5: se o commit falha (blip de DB, conflito de concorrência, violação de índice único
        // do PurchaseHistory numa corrida multi-instância), reexecuta os handlers num escopo NOVO
        // (re-lê o estado atual) por até N tentativas — antes a falha era só logada e os efeitos
        // (baixa de estoque/auditoria) eram perdidos permanentemente, sem retry.
        for (int attempt = 1; attempt <= MaxCommitAttempts; attempt++)
        {
            using var scope = _serviceProvider.CreateScope();
            var handlers = scope.ServiceProvider.GetServices(handlerType);

            bool executedAny = false;
            foreach (var handler in handlers)
            {
                if (handler == null || method == null) continue;
                try
                {
                    var task = (Task)method.Invoke(handler, new object[] { @event, cancellationToken })!;
                    await task;
                    executedAny = true;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Erro executando handler {HandlerName} para evento {EventName}", handler.GetType().Name, eventType.Name);
                }
            }

            if (!executedAny) return;

            try
            {
                var unitOfWork = scope.ServiceProvider.GetRequiredService<HomeSync.Api.Architecture.CQRS.IUnitOfWork>();
                await unitOfWork.CommitAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                if (attempt == MaxCommitAttempts)
                {
                    _logger.LogError(ex, "Falha ao comitar o evento {EventName} após {Attempts} tentativas — abandonado.", eventType.Name, MaxCommitAttempts);
                    return;
                }
                _logger.LogWarning(ex, "Falha ao comitar o evento {EventName} (tentativa {Attempt}/{Max}); retentando...", eventType.Name, attempt, MaxCommitAttempts);
                try { await Task.Delay(200 * attempt, cancellationToken); }
                catch (OperationCanceledException) { /* shutdown durante o retry */ }
                continue;
            }

            // Commit feito: só agora as ações pós-commit (ex.: broadcast "PantryUpdated") podem
            // rodar — antes disso o cliente recarregaria dados ainda não gravados.
            var postCommit = scope.ServiceProvider.GetService<IPostCommitQueue>();
            if (postCommit != null)
            {
                try
                {
                    await postCommit.DrainAsync();
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Falha em ação pós-commit do evento {EventName}", eventType.Name);
                }
            }
            return;
        }
    }
}
