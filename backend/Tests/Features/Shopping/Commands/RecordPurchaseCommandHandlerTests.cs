using FluentAssertions;
using HomeSync.Api.Architecture.Events;
using HomeSync.Api.DomainEvents;
using HomeSync.Api.Exceptions;
using HomeSync.Api.Features.Shopping;
using HomeSync.Api.Features.Shopping.Services;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;
using Moq;

namespace HomeSync.Api.Tests.Features.Shopping.Commands;

public class RecordPurchaseCommandHandlerTests
{
    private readonly Mock<IRepository<PurchaseRecord>> _recordsMock = new();
    private readonly Mock<IRepository<Tag>> _tagsMock = new();
    private readonly Mock<IPantryRestockService> _restockMock = new();
    private readonly Mock<IDomainEventDispatcher> _dispatcherMock = new();
    private readonly Mock<IUserContext> _contextMock = new();
    private readonly List<IDomainEvent> _published = new();

    public RecordPurchaseCommandHandlerTests()
    {
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-1");
        _contextMock.Setup(c => c.UserId).Returns("user-1");
        _contextMock.Setup(c => c.UserName).Returns("Ana");
        _dispatcherMock.Setup(d => d.Publish(It.IsAny<IDomainEvent>())).Callback<IDomainEvent>(_published.Add);
        _recordsMock.Setup(r => r.CreateAsync(It.IsAny<PurchaseRecord>(), It.IsAny<CancellationToken>()))
            .Returns((PurchaseRecord r, CancellationToken _) => Task.FromResult(r));
    }

    private RecordPurchaseCommandHandler CreateSut() =>
        new(_recordsMock.Object, _tagsMock.Object, _restockMock.Object, _dispatcherMock.Object, _contextMock.Object);

    private static RecordPurchaseLine Line(string name, double qty, string unit = "un", decimal? price = null, string? type = null) =>
        new(name, qty, unit, price, type);

    [Fact]
    public async Task Handle_SemItens_LancaBadRequest()
    {
        var act = () => CreateSut().HandleAsync(new RecordPurchaseCommand(null, null, new List<RecordPurchaseLine>(), "receipt"));

        await act.Should().ThrowAsync<BadRequestException>();
        _restockMock.Verify(r => r.RestockAsync(It.IsAny<string?>(), It.IsAny<IEnumerable<RestockLine>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_ItensInvalidos_SaoIgnorados_EListaVaziaLancaBadRequest()
    {
        var lines = new List<RecordPurchaseLine> { Line("", 1), Line("Leite", 0) };

        var act = () => CreateSut().HandleAsync(new RecordPurchaseCommand(null, null, lines, "receipt"));

        await act.Should().ThrowAsync<BadRequestException>();
    }

    [Fact]
    public async Task Handle_GravaRegistroComItensForaDaLista_ETotalCalculado()
    {
        var lines = new List<RecordPurchaseLine> { Line("Leite", 2, "L", 5m), Line("Pão", 1, "un", 8m) };

        var record = await CreateSut().HandleAsync(new RecordPurchaseCommand(null, null, lines, "receipt"));

        record.ProfileId.Should().Be("profile-1");
        record.ScopeName.Should().Be(Tag.DefaultName);
        record.Items.Should().HaveCount(2);
        record.Items.Should().OnlyContain(i => !i.WasPlanned, "veio de fora da lista");
        record.TotalSpent.Should().BeApproximately(18.0, 0.001); // 5×2 + 8×1
        record.FinishedByUserId.Should().Be("user-1");
        _recordsMock.Verify(r => r.CreateAsync(It.IsAny<PurchaseRecord>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_AbasteceADispensaComAsMesmasLinhas()
    {
        IEnumerable<RestockLine>? captured = null;
        _restockMock.Setup(r => r.RestockAsync("profile-1", It.IsAny<IEnumerable<RestockLine>>(), It.IsAny<CancellationToken>()))
            .Callback<string?, IEnumerable<RestockLine>, CancellationToken>((_, l, _) => captured = l.ToList())
            .Returns(Task.CompletedTask);
        var lines = new List<RecordPurchaseLine> { Line("Sabão", 1, "un", 12m, "Cleaning") };

        await CreateSut().HandleAsync(new RecordPurchaseCommand(null, null, lines, "receipt"));

        captured.Should().NotBeNull();
        var only = captured!.Single();
        only.Name.Should().Be("Sabão");
        only.Type.Should().Be("Cleaning");
        only.Price.Should().Be(12m);
    }

    [Fact]
    public async Task Handle_PublicaEventosDeHistoricoEAuditoria()
    {
        var lines = new List<RecordPurchaseLine> { Line("Leite", 1, "L", 5m) };

        await CreateSut().HandleAsync(new RecordPurchaseCommand(null, null, lines, "receipt"));

        _published.OfType<ShoppingItemsPurchasedEvent>().Should().ContainSingle()
            .Which.ItemNames.Should().BeEquivalentTo(new[] { "Leite" });
        _published.OfType<PurchaseRecordedEvent>().Should().ContainSingle()
            .Which.Source.Should().Be("receipt");
    }

    [Fact]
    public async Task Handle_ComEscopo_UsaONomeDaTag()
    {
        _tagsMock.Setup(t => t.GetByIdReadOnlyAsync("tag-1", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Tag { Id = "tag-1", Name = "Mercado", ProfileId = "profile-1" });

        var record = await CreateSut().HandleAsync(new RecordPurchaseCommand("tag-1", null, new List<RecordPurchaseLine> { Line("Leite", 1) }, "manual"));

        record.ScopeName.Should().Be("Mercado");
        record.ScopeTagId.Should().Be("tag-1");
    }

    [Fact]
    public async Task Handle_EscopoDeOutroPerfil_LancaForbidden()
    {
        _tagsMock.Setup(t => t.GetByIdReadOnlyAsync("tag-x", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Tag { Id = "tag-x", Name = "Alheia", ProfileId = "outro" });

        var act = () => CreateSut().HandleAsync(new RecordPurchaseCommand("tag-x", null, new List<RecordPurchaseLine> { Line("Leite", 1) }, null));

        await act.Should().ThrowAsync<ForbiddenException>();
    }

    [Fact]
    public async Task Handle_DataInformada_PersisteEmUtc()
    {
        var unspecified = new DateTime(2026, 9, 10, 12, 0, 0, DateTimeKind.Unspecified);

        var record = await CreateSut().HandleAsync(new RecordPurchaseCommand(null, unspecified, new List<RecordPurchaseLine> { Line("Leite", 1) }, null));

        record.PurchasedAt.Kind.Should().Be(DateTimeKind.Utc);
        record.PurchasedAt.Should().Be(new DateTime(2026, 9, 10, 12, 0, 0, DateTimeKind.Utc));
    }
}
