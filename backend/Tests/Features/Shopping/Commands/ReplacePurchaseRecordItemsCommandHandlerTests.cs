using FluentAssertions;
using HomeSync.Api.Exceptions;
using HomeSync.Api.Features.Shopping;
using HomeSync.Api.Features.Shopping.Services;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;
using Moq;

namespace HomeSync.Api.Tests.Features.Shopping.Commands;

public class ReplacePurchaseRecordItemsCommandHandlerTests
{
    private readonly Mock<IRepository<PurchaseRecord>> _recordsMock = new();
    private readonly Mock<IPantryRestockService> _restockMock = new();
    private readonly Mock<IUserContext> _contextMock = new();
    private readonly List<RestockLine> _restocked = new();
    private readonly List<RestockLine> _deducted = new();

    public ReplacePurchaseRecordItemsCommandHandlerTests()
    {
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-1");
        _restockMock.Setup(r => r.RestockAsync(It.IsAny<string?>(), It.IsAny<IEnumerable<RestockLine>>(), It.IsAny<CancellationToken>()))
            .Callback<string?, IEnumerable<RestockLine>, CancellationToken>((_, l, _) => _restocked.AddRange(l))
            .Returns(Task.CompletedTask);
        _restockMock.Setup(r => r.DeductAsync(It.IsAny<string?>(), It.IsAny<IEnumerable<RestockLine>>(), It.IsAny<CancellationToken>()))
            .Callback<string?, IEnumerable<RestockLine>, CancellationToken>((_, l, _) => _deducted.AddRange(l))
            .Returns(Task.CompletedTask);
    }

    private ReplacePurchaseRecordItemsCommandHandler CreateSut() =>
        new(_recordsMock.Object, _restockMock.Object, _contextMock.Object);

    private static PurchaseRecordItem Item(string name, double qty, string unit = "un", decimal? price = null, bool planned = true) =>
        new() { Name = name, Quantity = qty, Unit = unit, Price = price, WasPlanned = planned };

    private PurchaseRecord RecordWith(params PurchaseRecordItem[] items)
    {
        var record = new PurchaseRecord
        {
            Id = "rec-1",
            ProfileId = "profile-1",
            Items = items.ToList(),
            TotalSpent = items.Sum(i => (double)(i.Price ?? 0m) * i.Quantity),
        };
        _recordsMock.Setup(r => r.GetByIdAsync("rec-1", It.IsAny<CancellationToken>())).ReturnsAsync(record);
        return record;
    }

    [Fact]
    public async Task Handle_RegistroInexistente_LancaNotFound()
    {
        _recordsMock.Setup(r => r.GetByIdAsync("nao-existe", It.IsAny<CancellationToken>())).ReturnsAsync((PurchaseRecord?)null);

        var act = () => CreateSut().HandleAsync(new ReplacePurchaseRecordItemsCommand("nao-existe", new List<PurchaseRecordItem>()));

        await act.Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task Handle_RegistroDeOutroPerfil_LancaForbidden()
    {
        var record = RecordWith(Item("Leite", 1));
        record.ProfileId = "outro";

        var act = () => CreateSut().HandleAsync(new ReplacePurchaseRecordItemsCommand("rec-1", new List<PurchaseRecordItem>()));

        await act.Should().ThrowAsync<ForbiddenException>();
    }

    [Fact]
    public async Task Handle_SubstituiLinhas_ERecalculaTotal()
    {
        var record = RecordWith(Item("Leite", 2, "L", 5m));

        await CreateSut().HandleAsync(new ReplacePurchaseRecordItemsCommand("rec-1", new List<PurchaseRecordItem>
        {
            Item("Leite", 2, "L", 4.5m),
            Item("Chocolate", 1, "un", 10m, planned: false),
        }));

        record.Items.Should().HaveCount(2);
        record.TotalSpent.Should().BeApproximately(19.0, 0.001); // 4.5×2 + 10
        _recordsMock.Verify(r => r.Update("rec-1", record), Times.Once);
    }

    [Fact]
    public async Task Handle_ItemAusenteNaNota_DaBaixaTotalNaDispensa()
    {
        // A finalização tinha colocado 2 L de leite na despensa; a nota mostra que não foi comprado.
        RecordWith(Item("Leite", 2, "L", 5m), Item("Pão", 1, "un", 8m));

        await CreateSut().HandleAsync(new ReplacePurchaseRecordItemsCommand("rec-1", new List<PurchaseRecordItem>
        {
            Item("Pão", 1, "un", 8m),
        }));

        var only = _deducted.Should().ContainSingle().Subject;
        only.Name.Should().Be("Leite");
        only.Quantity.Should().Be(2);
        only.Unit.Should().Be("L");
        _restocked.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_QuantidadeMenorNaNota_DaBaixaSoDaDiferenca()
    {
        RecordWith(Item("Arroz", 5, "kg", 6m));

        await CreateSut().HandleAsync(new ReplacePurchaseRecordItemsCommand("rec-1", new List<PurchaseRecordItem>
        {
            Item("arroz", 3, "kg", 6m),
        }));

        _deducted.Should().ContainSingle().Which.Quantity.Should().Be(2);
        _restocked.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_ItemExtraOuMaior_ReabasteceADiferenca()
    {
        RecordWith(Item("Arroz", 1, "kg", 6m));

        await CreateSut().HandleAsync(new ReplacePurchaseRecordItemsCommand("rec-1", new List<PurchaseRecordItem>
        {
            Item("Arroz", 2, "kg", 6m),
            Item("Chocolate", 1, "un", 10m, planned: false),
        }));

        _restocked.Should().HaveCount(2);
        _restocked.Single(l => l.Name == "Arroz").Quantity.Should().Be(1);
        _restocked.Single(l => l.Name == "Chocolate").Quantity.Should().Be(1);
        _deducted.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_UnVersusUnidade_ContamComoAMesmaLinha()
    {
        RecordWith(Item("Ovo", 12, "un"));

        await CreateSut().HandleAsync(new ReplacePurchaseRecordItemsCommand("rec-1", new List<PurchaseRecordItem>
        {
            Item("Ovo", 12, "unidade"),
        }));

        _restocked.Should().BeEmpty();
        _deducted.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_ListaVazia_DaBaixaEmTudoEApagaORegistro()
    {
        RecordWith(Item("Leite", 2, "L", 5m));

        await CreateSut().HandleAsync(new ReplacePurchaseRecordItemsCommand("rec-1", new List<PurchaseRecordItem>()));

        _deducted.Should().ContainSingle().Which.Name.Should().Be("Leite");
        _recordsMock.Verify(r => r.DeleteAsync("rec-1", It.IsAny<CancellationToken>()), Times.Once);
        _recordsMock.Verify(r => r.Update(It.IsAny<string>(), It.IsAny<PurchaseRecord>()), Times.Never);
    }
}
