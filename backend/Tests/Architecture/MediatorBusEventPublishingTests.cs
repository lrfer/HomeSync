using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Architecture.Events;
using Microsoft.Extensions.DependencyInjection;

namespace HomeSync.Api.Tests.Architecture;

// R19-A4: eventos de domínio só podem chegar ao canal de background DEPOIS do commit real da
// transação — antes eram escritos dentro dela (consumidor podia ler dados não commitados, ou
// receber evento de transação que falhou no commit). Comandos aninhados não publicam nem
// apagam (Clear) os eventos do comando externo.
public class MediatorBusEventPublishingTests
{
    // --- Doublés ---

    private sealed record EventoTeste(string Nome) : IDomainEvent
    {
        public DateTime OccurredOn { get; } = DateTime.UtcNow;
    }

    private sealed class CanalCapturador : IBackgroundEventChannel
    {
        public List<IDomainEvent> Publicados { get; } = new();

        public void TryWrite(IDomainEvent domainEvent) => Publicados.Add(domainEvent);

        public IAsyncEnumerable<IDomainEvent> ReadAllAsync(CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public bool TryRead(out IDomainEvent? domainEvent)
        {
            domainEvent = null;
            return false;
        }
    }

    /// <summary>
    /// UoW fake com semântica transacional observável: rastreia profundidade (p/ aninhamento),
    /// pode falhar no commit da transação (depois da action) e registra a ordem commit→publish.
    /// </summary>
    private sealed class UowFake : IUnitOfWork
    {
        private int _depth;
        public bool FalharNoCommitDaTransacao { get; set; }
        public bool TransacaoCommitada { get; private set; }
        public CanalCapturador? CanalParaOrdem { get; set; }
        public int EventosPublicadosAntesDoCommit { get; private set; } = -1;

        public bool HasActiveTransaction => _depth > 0;

        public Task<int> CommitAsync(CancellationToken cancellationToken = default) => Task.FromResult(0);

        public Task ExecuteInTransactionAsync(Func<Task> action, CancellationToken cancellationToken = default) =>
            ExecuteInTransactionAsync(async () => { await action(); return true; }, cancellationToken);

        public async Task<T> ExecuteInTransactionAsync<T>(Func<Task<T>> action, CancellationToken cancellationToken = default)
        {
            if (_depth > 0)
            {
                return await action(); // re-entrante, como o EfUnitOfWork real
            }

            _depth++;
            try
            {
                var result = await action();
                if (FalharNoCommitDaTransacao)
                {
                    throw new InvalidOperationException("Falha simulada no commit da transação");
                }
                // Momento do commit real: registra quantos eventos já estavam no canal.
                EventosPublicadosAntesDoCommit = CanalParaOrdem?.Publicados.Count ?? -1;
                TransacaoCommitada = true;
                return result;
            }
            finally
            {
                _depth--;
            }
        }
    }

    private sealed record ComandoSimples(string Evento) : ICommand;

    private sealed class ComandoSimplesHandler : ICommandHandler<ComandoSimples>
    {
        private readonly IDomainEventDispatcher _dispatcher;
        public ComandoSimplesHandler(IDomainEventDispatcher dispatcher) => _dispatcher = dispatcher;

        public Task HandleAsync(ComandoSimples command, CancellationToken cancellationToken = default)
        {
            _dispatcher.Publish(new EventoTeste(command.Evento));
            return Task.CompletedTask;
        }
    }

    private sealed record ComandoQueFalha : ICommand;

    private sealed class ComandoQueFalhaHandler : ICommandHandler<ComandoQueFalha>
    {
        private readonly IDomainEventDispatcher _dispatcher;
        public ComandoQueFalhaHandler(IDomainEventDispatcher dispatcher) => _dispatcher = dispatcher;

        public Task HandleAsync(ComandoQueFalha command, CancellationToken cancellationToken = default)
        {
            _dispatcher.Publish(new EventoTeste("nunca-deve-sair"));
            throw new InvalidOperationException("handler falhou");
        }
    }

    private sealed record ComandoExterno : ICommand;

    private sealed class ComandoExternoHandler : ICommandHandler<ComandoExterno>
    {
        private readonly IDomainEventDispatcher _dispatcher;
        private readonly IMediatorBus _bus;

        public ComandoExternoHandler(IDomainEventDispatcher dispatcher, IMediatorBus bus)
        {
            _dispatcher = dispatcher;
            _bus = bus;
        }

        public async Task HandleAsync(ComandoExterno command, CancellationToken cancellationToken = default)
        {
            _dispatcher.Publish(new EventoTeste("externo"));
            // Comando aninhado (mesmo escopo): NÃO pode apagar nem publicar o evento "externo".
            await _bus.SendAsync(new ComandoSimples("interno"), cancellationToken);
        }
    }

    private static (IMediatorBus Bus, UowFake Uow, CanalCapturador Canal) CriarPipeline()
    {
        var uow = new UowFake();
        var canal = new CanalCapturador();
        uow.CanalParaOrdem = canal;

        var services = new ServiceCollection();
        services.AddScoped<IUnitOfWork>(_ => uow);
        services.AddScoped<IDomainEventDispatcher, ScopedDomainEventDispatcher>();
        services.AddSingleton<IBackgroundEventChannel>(canal);
        services.AddScoped<IMediatorBus, MediatorBus>();
        services.AddScoped<ICommandHandler<ComandoSimples>, ComandoSimplesHandler>();
        services.AddScoped<ICommandHandler<ComandoQueFalha>, ComandoQueFalhaHandler>();
        services.AddScoped<ICommandHandler<ComandoExterno>, ComandoExternoHandler>();

        var scope = services.BuildServiceProvider().CreateScope();
        return (scope.ServiceProvider.GetRequiredService<IMediatorBus>(), uow, canal);
    }

    [Fact]
    public async Task ComandoComSucesso_PublicaEventoSomenteAposCommit()
    {
        var (bus, uow, canal) = CriarPipeline();

        await bus.SendAsync(new ComandoSimples("ok"));

        canal.Publicados.Should().ContainSingle().Which.Should().BeOfType<EventoTeste>()
            .Which.Nome.Should().Be("ok");
        uow.TransacaoCommitada.Should().BeTrue();
        uow.EventosPublicadosAntesDoCommit.Should().Be(0, "nenhum evento pode estar no canal antes do commit da transação");
    }

    [Fact]
    public async Task HandlerQueFalha_NaoPublicaNenhumEvento()
    {
        var (bus, _, canal) = CriarPipeline();

        var act = () => bus.SendAsync(new ComandoQueFalha());

        await act.Should().ThrowAsync<InvalidOperationException>();
        canal.Publicados.Should().BeEmpty();
    }

    [Fact]
    public async Task FalhaNoCommitDaTransacao_NaoPublicaEventoFantasma()
    {
        // A regressão do R19-A4: antes o TryWrite acontecia DENTRO da transação — uma falha no
        // commit deixava o evento fantasma no canal.
        var (bus, uow, canal) = CriarPipeline();
        uow.FalharNoCommitDaTransacao = true;

        var act = () => bus.SendAsync(new ComandoSimples("fantasma"));

        await act.Should().ThrowAsync<InvalidOperationException>();
        canal.Publicados.Should().BeEmpty();
    }

    [Fact]
    public async Task ComandoAninhado_NaoApagaNemDuplicaEventosDoExterno_PublicaTudoAposCommitExterno()
    {
        var (bus, uow, canal) = CriarPipeline();

        await bus.SendAsync(new ComandoExterno());

        canal.Publicados.Should().HaveCount(2);
        canal.Publicados.Should().AllBeOfType<EventoTeste>();
        canal.Publicados.ConvertAll(e => ((EventoTeste)e).Nome).Should().BeEquivalentTo(new[] { "externo", "interno" });
        uow.EventosPublicadosAntesDoCommit.Should().Be(0, "o aninhado não pode publicar antes do commit externo");
    }
}
