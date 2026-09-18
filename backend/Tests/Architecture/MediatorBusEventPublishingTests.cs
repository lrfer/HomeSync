using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Architecture.Events;
using Microsoft.Extensions.DependencyInjection;

namespace HomeSync.Api.Tests.Architecture;

/// <summary>
/// R23-A2: os eventos de domínio vão para o OUTBOX, dentro da transação do comando mais externo.
/// As garantias do R19-A4 continuam, por outro mecanismo:
/// <list type="bullet">
///   <item>o evento é gravado ANTES do commit, como parte da mesma transação — se o commit
///         falhar, o banco desfaz a linha junto (coberto no teste de integração do outbox);</item>
///   <item>o processador só é AVISADO depois do commit, e nunca por um comando que falhou;</item>
///   <item>comando aninhado não grava nem apaga os eventos do externo.</item>
/// </list>
/// </summary>
public class MediatorBusEventPublishingTests
{
    // --- Dublês ---

    private sealed record EventoTeste(string Nome) : IDomainEvent
    {
        public DateTime OccurredOn { get; init; } = DateTime.UtcNow;
    }

    private sealed class OutboxCapturador : IOutboxWriter
    {
        public List<IDomainEvent> Gravados { get; } = new();
        public int Chamadas { get; private set; }

        public void Add(IReadOnlyList<IDomainEvent> events)
        {
            Chamadas++;
            Gravados.AddRange(events);
        }
    }

    private sealed class SinalCapturador : IOutboxSignal
    {
        public int Avisos { get; private set; }
        public void Notify() => Avisos++;
        public Task WaitAsync(TimeSpan timeout, CancellationToken cancellationToken) => Task.CompletedTask;
    }

    /// <summary>
    /// UoW fake com semântica transacional observável: rastreia profundidade (aninhamento), pode
    /// falhar no commit da transação e fotografa outbox e sinal no instante do commit.
    /// </summary>
    private sealed class UowFake : IUnitOfWork
    {
        private int _depth;
        public bool FalharNoCommitDaTransacao { get; set; }
        public bool TransacaoCommitada { get; private set; }
        public OutboxCapturador? Outbox { get; set; }
        public SinalCapturador? Sinal { get; set; }
        public int EventosNoOutboxNoCommit { get; private set; } = -1;
        public int AvisosAntesDoCommit { get; private set; } = -1;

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
                // Instante do commit real.
                EventosNoOutboxNoCommit = Outbox?.Gravados.Count ?? -1;
                AvisosAntesDoCommit = Sinal?.Avisos ?? -1;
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

    private sealed record ComandoSemEvento : ICommand;

    private sealed class ComandoSemEventoHandler : ICommandHandler<ComandoSemEvento>
    {
        public Task HandleAsync(ComandoSemEvento command, CancellationToken cancellationToken = default) => Task.CompletedTask;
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
            // Comando aninhado (mesmo escopo): NÃO pode gravar nem apagar o evento "externo".
            await _bus.SendAsync(new ComandoSimples("interno"), cancellationToken);
        }
    }

    private static (IMediatorBus Bus, UowFake Uow, OutboxCapturador Outbox, SinalCapturador Sinal) CriarPipeline()
    {
        var outbox = new OutboxCapturador();
        var sinal = new SinalCapturador();
        var uow = new UowFake { Outbox = outbox, Sinal = sinal };

        var services = new ServiceCollection();
        services.AddScoped<IUnitOfWork>(_ => uow);
        services.AddScoped<IDomainEventDispatcher, ScopedDomainEventDispatcher>();
        services.AddScoped<IOutboxWriter>(_ => outbox);
        services.AddSingleton<IOutboxSignal>(sinal);
        services.AddScoped<IMediatorBus, MediatorBus>();
        services.AddScoped<ICommandHandler<ComandoSimples>, ComandoSimplesHandler>();
        services.AddScoped<ICommandHandler<ComandoSemEvento>, ComandoSemEventoHandler>();
        services.AddScoped<ICommandHandler<ComandoQueFalha>, ComandoQueFalhaHandler>();
        services.AddScoped<ICommandHandler<ComandoExterno>, ComandoExternoHandler>();

        var scope = services.BuildServiceProvider().CreateScope();
        return (scope.ServiceProvider.GetRequiredService<IMediatorBus>(), uow, outbox, sinal);
    }

    [Fact]
    public async Task ComandoComSucesso_GravaNoOutboxDentroDaTransacao_EAvisaSoDepoisDoCommit()
    {
        var (bus, uow, outbox, sinal) = CriarPipeline();

        await bus.SendAsync(new ComandoSimples("ok"));

        outbox.Gravados.Should().ContainSingle().Which.Should().BeOfType<EventoTeste>()
            .Which.Nome.Should().Be("ok");
        uow.TransacaoCommitada.Should().BeTrue();
        uow.EventosNoOutboxNoCommit.Should().Be(1, "o evento faz parte da transação: tem de estar gravado quando ela commita");
        uow.AvisosAntesDoCommit.Should().Be(0, "o processador não pode ser acordado antes do commit");
        sinal.Avisos.Should().Be(1);
    }

    [Fact]
    public async Task HandlerQueFalha_NaoGravaNemAvisa()
    {
        var (bus, _, outbox, sinal) = CriarPipeline();

        var act = () => bus.SendAsync(new ComandoQueFalha());

        await act.Should().ThrowAsync<InvalidOperationException>();
        outbox.Gravados.Should().BeEmpty();
        sinal.Avisos.Should().Be(0);
    }

    [Fact]
    public async Task FalhaNoCommitDaTransacao_NaoAvisaOProcessador()
    {
        // A linha do outbox é desfeita pelo rollback do banco (ver OutboxIntegrationTests);
        // aqui garantimos que ninguém é acordado por um comando que não aconteceu.
        var (bus, uow, _, sinal) = CriarPipeline();
        uow.FalharNoCommitDaTransacao = true;

        var act = () => bus.SendAsync(new ComandoSimples("fantasma"));

        await act.Should().ThrowAsync<InvalidOperationException>();
        sinal.Avisos.Should().Be(0);
    }

    [Fact]
    public async Task ComandoSemEvento_NaoAvisa()
    {
        var (bus, _, outbox, sinal) = CriarPipeline();

        await bus.SendAsync(new ComandoSemEvento());

        outbox.Chamadas.Should().Be(0);
        sinal.Avisos.Should().Be(0);
    }

    [Fact]
    public async Task ComandoAninhado_GravaTudoUmaVezSo_NoNivelExterno()
    {
        var (bus, uow, outbox, sinal) = CriarPipeline();

        await bus.SendAsync(new ComandoExterno());

        outbox.Chamadas.Should().Be(1, "só o comando mais externo grava — o aninhado não abre gravação própria");
        outbox.Gravados.ConvertAll(e => ((EventoTeste)e).Nome).Should().BeEquivalentTo(new[] { "externo", "interno" });
        uow.EventosNoOutboxNoCommit.Should().Be(2);
        sinal.Avisos.Should().Be(1);
    }
}
