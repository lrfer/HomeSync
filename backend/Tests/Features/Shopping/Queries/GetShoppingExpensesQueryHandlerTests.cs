using System.Linq.Expressions;
using FluentAssertions;
using HomeSync.Api.Features.Shopping;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;
using Moq;

namespace HomeSync.Api.Tests.Features.Shopping.Queries;

/// <summary>
/// Os gastos passaram a vir de <see cref="PurchaseRecord"/>: antes eram lidos dos ShoppingItems
/// marcados, e finalizar a lista apagava esses itens — levando o histórico junto.
/// </summary>
public class GetShoppingExpensesQueryHandlerTests
{
    private readonly Mock<IRepository<PurchaseRecord>> _repoMock = new();
    private readonly Mock<IUserContext> _contextMock = new();
    private readonly GetShoppingExpensesQueryHandler _sut;

    public GetShoppingExpensesQueryHandlerTests()
    {
        _contextMock.Setup(c => c.ActiveProfileId).Returns("profile-1");
        _sut = new GetShoppingExpensesQueryHandler(_repoMock.Object, _contextMock.Object);
    }

    private void GivenRecords(params PurchaseRecord[] records) =>
        _repoMock
            .Setup(r => r.FindReadOnlyAsync(It.IsAny<Expression<Func<PurchaseRecord, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(records.ToList());

    private static PurchaseRecord Record(DateTime at, double total, params PurchaseRecordItem[] items) => new()
    {
        Id = Guid.NewGuid().ToString(),
        ProfileId = "profile-1",
        PurchasedAt = at,
        TotalSpent = total,
        Items = items.ToList(),
    };

    [Fact]
    public async Task Handle_SemRegistros_RetornaTotalZero()
    {
        GivenRecords();

        var result = await _sut.HandleAsync(new GetShoppingExpensesQuery(
            new DateTime(2026, 6, 1), new DateTime(2026, 6, 30)));

        result.TotalSpent.Should().Be(0);
        result.Records.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_SomaOTotalDosRegistros()
    {
        GivenRecords(
            Record(new DateTime(2026, 6, 10), 13.0),
            Record(new DateTime(2026, 6, 11), 7.5));

        var result = await _sut.HandleAsync(new GetShoppingExpensesQuery(
            new DateTime(2026, 6, 1), new DateTime(2026, 6, 30)));

        result.TotalSpent.Should().BeApproximately(20.5, 0.001);
    }

    [Fact]
    public async Task Handle_SeparaOGastoComItensFORAdaLista()
    {
        GivenRecords(Record(new DateTime(2026, 6, 10), 30.0,
            new PurchaseRecordItem { Name = "Leite", Price = 5.0m, Quantity = 2, WasPlanned = true },
            new PurchaseRecordItem { Name = "Chocolate", Price = 10.0m, Quantity = 2, WasPlanned = false }));

        var result = await _sut.HandleAsync(new GetShoppingExpensesQuery(
            new DateTime(2026, 6, 1), new DateTime(2026, 6, 30)));

        // Vem de graça do WasPlanned: é o "R$ X em itens fora da lista" da aba Gastos.
        result.UnplannedSpent.Should().BeApproximately(20.0, 0.001);
    }

    [Fact]
    public async Task Handle_ItemSemPreco_ContaComoZeroNoNaoPlanejado()
    {
        GivenRecords(Record(new DateTime(2026, 6, 5), 0,
            new PurchaseRecordItem { Name = "Sal", Price = null, Quantity = 1, WasPlanned = false }));

        var result = await _sut.HandleAsync(new GetShoppingExpensesQuery(
            new DateTime(2026, 6, 1), new DateTime(2026, 6, 30)));

        result.UnplannedSpent.Should().Be(0);
    }

    [Fact]
    public async Task Handle_RetornaRegistrosDoMaisRecenteParaOMaisAntigo()
    {
        GivenRecords(
            Record(new DateTime(2026, 6, 5), 1),
            Record(new DateTime(2026, 6, 10), 1));

        var result = await _sut.HandleAsync(new GetShoppingExpensesQuery(
            new DateTime(2026, 6, 1), new DateTime(2026, 6, 30)));

        result.Records[0].PurchasedAt.Should().Be(new DateTime(2026, 6, 10));
    }

    [Fact]
    public async Task Handle_ConsultaORepositorioUmaVez()
    {
        GivenRecords();

        await _sut.HandleAsync(new GetShoppingExpensesQuery(
            new DateTime(2026, 6, 1), new DateTime(2026, 6, 30)));

        _repoMock.Verify(
            r => r.FindReadOnlyAsync(It.IsAny<Expression<Func<PurchaseRecord, bool>>>(), It.IsAny<CancellationToken>()),
            Times.Once);
    }
}
