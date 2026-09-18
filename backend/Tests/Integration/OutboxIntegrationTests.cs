using FluentAssertions;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Architecture.Events;
using HomeSync.Api.DomainEvents;
using HomeSync.Api.Features.Auth.Commands;
using HomeSync.Api.Features.Shopping;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace HomeSync.Api.Tests.Integration;

/// <summary>
/// R23-A2: outbox transacional contra Postgres real. Cobre o que os testes de unidade não
/// alcançam: atomicidade de verdade (rollback desfaz a linha do outbox), o SQL de reivindicação
/// com lease/SKIP LOCKED, e o processamento "tudo ou nada" por mensagem.
/// </summary>
[Collection("Integration")]
public class OutboxIntegrationTests
{
    private readonly IntegrationTestFixture _fixture;

    public OutboxIntegrationTests(IntegrationTestFixture fixture)
    {
        _fixture = fixture;
    }

    /// <summary>
    /// Filtro de conteúdo do Payload: é <c>jsonb</c>, então a busca é por CONTENÇÃO (<c>@&gt;</c>) —
    /// <c>string.Contains</c> vira LIKE, que o Postgres não aceita em jsonb.
    /// </summary>
    private static string PayloadCom(object fragmento) => System.Text.Json.JsonSerializer.Serialize(fragmento);

    /// <summary>Handler que sempre falha — prova que um handler quebrado desfaz os demais.</summary>
    private sealed class HandlerQueFalha : IDomainEventHandler<ShoppingItemsPurchasedEvent>
    {
        public Task HandleAsync(ShoppingItemsPurchasedEvent domainEvent, CancellationToken cancellationToken = default)
            => throw new InvalidOperationException("handler de teste quebrou");
    }

    /// <summary>
    /// Simula OUTRA réplica reivindicando a mensagem no meio do processamento (lease vencido):
    /// troca o LeaseId por fora, numa conexão própria, antes de o processador marcar a mensagem.
    /// </summary>
    private sealed class HandlerQuePerdeOLease : IDomainEventHandler<ShoppingItemsPurchasedEvent>
    {
        private readonly IServiceScopeFactory _scopeFactory;

        public HandlerQuePerdeOLease(IServiceScopeFactory scopeFactory)
        {
            _scopeFactory = scopeFactory;
        }

        public async Task HandleAsync(ShoppingItemsPurchasedEvent domainEvent, CancellationToken cancellationToken = default)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var doPerfil = PayloadCom(new { domainEvent.ActiveProfileId });
            await db.OutboxMessages
                .Where(m => m.ProcessedAt == null && EF.Functions.JsonContains(m.Payload, doPerfil))
                .ExecuteUpdateAsync(u => u.SetProperty(m => m.LeaseId, Guid.NewGuid()), cancellationToken);
        }
    }

    /// <summary>Comando de teste: publica um evento e depois viola um índice único no commit.</summary>
    private sealed record ComandoQueFalhaNoCommit(string Email) : ICommand;

    private sealed class ComandoQueFalhaNoCommitHandler : ICommandHandler<ComandoQueFalhaNoCommit>
    {
        private readonly IDomainEventDispatcher _dispatcher;
        private readonly AppDbContext _db;

        public ComandoQueFalhaNoCommitHandler(IDomainEventDispatcher dispatcher, AppDbContext db)
        {
            _dispatcher = dispatcher;
            _db = db;
        }

        public Task HandleAsync(ComandoQueFalhaNoCommit command, CancellationToken cancellationToken = default)
        {
            _dispatcher.Publish(new ShoppingItemsPurchasedEvent(new[] { "fantasma" }, "perfil-x", "user-x"));
            // Dois usuários com o mesmo e-mail: o índice único estoura NO SaveChanges, que é o
            // mesmo SaveChanges que grava a linha do outbox.
            _db.Users.Add(new User { Id = Guid.NewGuid().ToString(), Email = command.Email, Name = "A" });
            _db.Users.Add(new User { Id = Guid.NewGuid().ToString(), Email = command.Email, Name = "B" });
            return Task.CompletedTask;
        }
    }

    private ServiceProvider Provider(string profileId, bool handlerQueFalha = false, bool perdeLease = false) =>
        IntegrationServiceProvider.Build(_fixture, profileId, out _, services =>
        {
            // Pipeline de eventos REAL no lugar do dispatcher no-op.
            services.AddScoped<ScopedDomainEventDispatcher>();
            services.AddScoped<IDomainEventDispatcher>(sp => sp.GetRequiredService<ScopedDomainEventDispatcher>());
            services.AddScoped<IOutboxWriter, EfOutboxWriter>();
            services.AddSingleton<IOutboxSignal, OutboxSignal>();
            services.AddScoped<IPostCommitQueue, PostCommitQueue>();

            services.AddScoped<IDomainEventHandler<ShoppingItemsPurchasedEvent>, ShoppingItemsPurchasedHandler>();
            if (handlerQueFalha)
                services.AddScoped<IDomainEventHandler<ShoppingItemsPurchasedEvent>, HandlerQueFalha>();
            if (perdeLease)
                services.AddScoped<IDomainEventHandler<ShoppingItemsPurchasedEvent>, HandlerQuePerdeOLease>();

            services.AddScoped<ICommandHandler<ComandoQueFalhaNoCommit>, ComandoQueFalhaNoCommitHandler>();
        });

    private static OutboxProcessor Processor(ServiceProvider sp) =>
        new(sp.GetRequiredService<IServiceScopeFactory>(), sp.GetRequiredService<IOutboxSignal>(),
            NullLogger<OutboxProcessor>.Instance);

    private static async Task<Guid> InserirMensagem(ServiceProvider sp, IDomainEvent evento, DateTime? lockedUntil = null)
    {
        using var scope = sp.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var msg = OutboxSerializer.ToMessage(evento);
        msg.LockedUntil = lockedUntil;
        db.OutboxMessages.Add(msg);
        await db.SaveChangesAsync();
        return msg.Id;
    }

    private static async Task<OutboxMessage> Ler(ServiceProvider sp, Guid id)
    {
        using var scope = sp.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>()
            .OutboxMessages.AsNoTracking().SingleAsync(m => m.Id == id);
    }

    private static async Task LiberarLease(ServiceProvider sp, Guid id)
    {
        using var scope = sp.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.OutboxMessages.Where(m => m.Id == id)
            .ExecuteUpdateAsync(u => u.SetProperty(m => m.LockedUntil, (DateTime?)null));
    }

    [Fact]
    public async Task ComandoComSucesso_GravaEventoNoOutbox_ComoPendente()
    {
        var perfil = $"outbox-ok-{Guid.NewGuid()}";
        await using var sp = Provider(perfil);
        var bus = sp.GetRequiredService<IMediatorBus>();

        var item = await bus.SendAsync(new CreateShoppingItemCommand(
            new ShoppingItem { Name = $"arroz-{Guid.NewGuid()}", Quantity = 1, Unit = "un" }, null));
        await bus.SendAsync(new FinishShoppingListCommand(null, new[] { item.Id! }));

        using var scope = sp.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var doItem = PayloadCom(new { ItemNames = new[] { item.Name } });
        var pendentes = await db.OutboxMessages.AsNoTracking()
            .Where(m => m.Type == typeof(ShoppingItemsPurchasedEvent).FullName
                && EF.Functions.JsonContains(m.Payload, doItem))
            .ToListAsync();

        pendentes.Should().ContainSingle();
        pendentes[0].ProcessedAt.Should().BeNull();
    }

    /// <summary>
    /// A garantia central: evento e estado commitam juntos. O commit falha por violação de
    /// índice único → a linha do outbox, gravada no MESMO SaveChanges, também não existe.
    /// </summary>
    [Fact]
    public async Task FalhaNoCommit_NaoDeixaEventoFantasmaNoOutbox()
    {
        await using var sp = Provider($"outbox-rollback-{Guid.NewGuid()}");
        var bus = sp.GetRequiredService<IMediatorBus>();
        var email = $"dup-{Guid.NewGuid()}@test.com";

        var act = () => bus.SendAsync(new ComandoQueFalhaNoCommit(email));
        await act.Should().ThrowAsync<Exception>();

        using var scope = sp.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var fantasma = PayloadCom(new { ItemNames = new[] { "fantasma" }, ActiveProfileId = "perfil-x" });
        (await db.OutboxMessages.AnyAsync(m => EF.Functions.JsonContains(m.Payload, fantasma)))
            .Should().BeFalse("o rollback do commit tem de levar a linha do outbox junto");
        (await db.Users.AnyAsync(u => u.Email == email)).Should().BeFalse();
    }

    [Fact]
    public async Task Processador_RodaHandler_EMarcaProcessadoNoMesmoCommit()
    {
        var perfil = $"outbox-proc-{Guid.NewGuid()}";
        await using var sp = Provider(perfil);
        var nome = $"feijao-{Guid.NewGuid():N}";
        var id = await InserirMensagem(sp, new ShoppingItemsPurchasedEvent(new[] { nome }, perfil, "user-1"));

        await Processor(sp).ProcessBatchAsync(CancellationToken.None);

        var msg = await Ler(sp, id);
        msg.ProcessedAt.Should().NotBeNull();
        msg.Attempts.Should().Be(0);

        using var scope = sp.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        (await db.PurchaseHistories.AnyAsync(h => h.ProfileId == perfil && h.Name == nome))
            .Should().BeTrue("o efeito do handler foi persistido junto com a marca de processado");
    }

    /// <summary>
    /// Falha de UM handler reprocessa a mensagem inteira. Antes o handler que dava certo
    /// commitava e o que falhava se perdia — metade do efeito de um evento.
    /// </summary>
    [Fact]
    public async Task HandlerQueFalha_DesfazOsDemais_ContaTentativa_EViraDeadLetter()
    {
        var perfil = $"outbox-dead-{Guid.NewGuid()}";
        await using var sp = Provider(perfil, handlerQueFalha: true);
        var nome = $"lentilha-{Guid.NewGuid():N}";
        var id = await InserirMensagem(sp, new ShoppingItemsPurchasedEvent(new[] { nome }, perfil, "user-1"));
        var processor = Processor(sp);

        for (int tentativa = 1; tentativa <= OutboxProcessor.MaxAttempts; tentativa++)
        {
            await processor.ProcessBatchAsync(CancellationToken.None);
            var msg = await Ler(sp, id);
            msg.Attempts.Should().Be(tentativa);
            msg.ProcessedAt.Should().BeNull();
            msg.LastError.Should().Contain("handler de teste quebrou");
            await LiberarLease(sp, id); // pula o backoff para o teste não esperar
        }

        // Dead-letter: não é mais reivindicada.
        (await processor.ProcessBatchAsync(CancellationToken.None)).Should().Be(0);

        using var scope = sp.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        (await db.PurchaseHistories.AnyAsync(h => h.ProfileId == perfil && h.Name == nome))
            .Should().BeFalse("o handler que deu certo NÃO pode commitar quando outro do mesmo evento falhou");
    }

    [Fact]
    public async Task MensagemComLeaseVigente_NaoEReivindicada()
    {
        var perfil = $"outbox-lease-{Guid.NewGuid()}";
        await using var sp = Provider(perfil);
        var id = await InserirMensagem(sp,
            new ShoppingItemsPurchasedEvent(new[] { "x" }, perfil, "u"),
            lockedUntil: DateTime.UtcNow.AddMinutes(5)); // outra réplica está com ela

        await Processor(sp).ProcessBatchAsync(CancellationToken.None);

        (await Ler(sp, id)).ProcessedAt.Should().BeNull("o lease pertence a outra réplica");
    }

    /// <summary>
    /// Handler mais lento que o lease: outra réplica reivindicou no meio. Marcar como processado
    /// exige o MESMO LeaseId — sem ele, os efeitos deste processamento são desfeitos, em vez de
    /// aplicados duas vezes (a baixa na despensa ao cozinhar, por exemplo).
    /// </summary>
    [Fact]
    public async Task LeasePerdidoNoMeio_DesfazEfeitos_ENaoMarcaProcessado()
    {
        var perfil = $"outbox-lease-lost-{Guid.NewGuid()}";
        await using var sp = Provider(perfil, perdeLease: true);
        var nome = $"grao-{Guid.NewGuid():N}";
        var id = await InserirMensagem(sp, new ShoppingItemsPurchasedEvent(new[] { nome }, perfil, "user-1"));

        await Processor(sp).ProcessBatchAsync(CancellationToken.None);

        var msg = await Ler(sp, id);
        msg.ProcessedAt.Should().BeNull("o lease já era de outra réplica");
        msg.Attempts.Should().Be(0, "perder o lease não é falha do evento");

        using var scope = sp.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        (await db.PurchaseHistories.AnyAsync(h => h.ProfileId == perfil && h.Name == nome))
            .Should().BeFalse("quem ficou com o lease é que aplica o efeito — uma vez só");
    }

    [Fact]
    public async Task TipoDesconhecido_VaiDiretoParaDeadLetter()
    {
        await using var sp = Provider($"outbox-poison-{Guid.NewGuid()}");
        Guid id;
        using (var scope = sp.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var msg = new OutboxMessage
            {
                Id = Guid.NewGuid(),
                Type = "System.Diagnostics.Process", // tipo fora da lista branca
                Payload = "{}",
                OccurredOn = DateTime.UtcNow,
            };
            db.OutboxMessages.Add(msg);
            await db.SaveChangesAsync();
            id = msg.Id;
        }

        await Processor(sp).ProcessBatchAsync(CancellationToken.None);

        var lida = await Ler(sp, id);
        lida.Attempts.Should().Be(OutboxProcessor.MaxAttempts, "payload ilegível não melhora com retry");
        lida.LastError.Should().Contain("desconhecido");
    }
}
