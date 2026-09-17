using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using FluentAssertions;
using HomeSync.Api.DomainEvents;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace HomeSync.Api.Tests.DomainEvents;

public class ShoppingItemsPurchasedHandlerTests
{
    private readonly Mock<IRepository<PurchaseHistory>> _historyMock = new();

    // DbContext without provider: EF operations throw, caught by the catalog try/catch
    private static AppDbContext CreateEmptyDbContext()
    {
        var opts = new DbContextOptionsBuilder<AppDbContext>().Options;
        return new AppDbContext(opts);
    }

    private ShoppingItemsPurchasedHandler CreateSut() =>
        new(_historyMock.Object, CreateEmptyDbContext(),
            NullLogger<ShoppingItemsPurchasedHandler>.Instance);

    private static ShoppingItemsPurchasedEvent Purchased(string activeProfileId = "profile-1", params string[] names) =>
        new(new List<string>(names), activeProfileId, "user-1");

    [Fact]
    public async Task HandleAsync_ListaVazia_NaoFazNada()
    {
        var sut = CreateSut();

        await sut.HandleAsync(Purchased("profile-1"));

        _historyMock.Verify(r => r.FindOneAsync(It.IsAny<System.Linq.Expressions.Expression<Func<PurchaseHistory, bool>>>(), It.IsAny<System.Threading.CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task HandleAsync_NomeVazio_NaoFazNada()
    {
        var sut = CreateSut();

        await sut.HandleAsync(Purchased("profile-1", "", "   "));

        _historyMock.Verify(r => r.FindOneAsync(It.IsAny<System.Linq.Expressions.Expression<Func<PurchaseHistory, bool>>>(), It.IsAny<System.Threading.CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task HandleAsync_SemHistorico_CriaNovaEntrada()
    {
        _historyMock.Setup(r => r.FindOneAsync(It.IsAny<System.Linq.Expressions.Expression<Func<PurchaseHistory, bool>>>(), It.IsAny<System.Threading.CancellationToken>()))
            .ReturnsAsync((PurchaseHistory?)null);
        var sut = CreateSut();

        await sut.HandleAsync(Purchased("profile-1", "Arroz"));

        _historyMock.Verify(r => r.CreateAsync(It.Is<PurchaseHistory>(h =>
            h.Name == "Arroz" &&
            h.ProfileId == "profile-1" &&
            h.TimesBought == 1), It.IsAny<System.Threading.CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task HandleAsync_ComHistoricoExistente_IncrementaTimesBought()
    {
        var existing = new PurchaseHistory
        {
            Id = "hist-1",
            Name = "Arroz",
            ProfileId = "profile-1",
            TimesBought = 3,
            LastBoughtAt = DateTime.UtcNow.AddDays(-7)
        };
        _historyMock.Setup(r => r.FindOneAsync(It.IsAny<System.Linq.Expressions.Expression<Func<PurchaseHistory, bool>>>(), It.IsAny<System.Threading.CancellationToken>()))
            .ReturnsAsync(existing);
        var sut = CreateSut();

        await sut.HandleAsync(Purchased("profile-1", "Arroz"));

        existing.TimesBought.Should().Be(4);
        _historyMock.Verify(r => r.Update("hist-1", existing), Times.Once);
    }

    [Fact]
    public async Task HandleAsync_ComHistoricoExistente_AtualizaLastBoughtAt()
    {
        var before = DateTime.UtcNow.AddDays(-1);
        var existing = new PurchaseHistory { Id = "hist-1", Name = "Leite", ProfileId = "profile-1", TimesBought = 1, LastBoughtAt = before };
        _historyMock.Setup(r => r.FindOneAsync(It.IsAny<System.Linq.Expressions.Expression<Func<PurchaseHistory, bool>>>(), It.IsAny<System.Threading.CancellationToken>()))
            .ReturnsAsync(existing);
        var sut = CreateSut();

        await sut.HandleAsync(Purchased("profile-1", "Leite"));

        existing.LastBoughtAt.Should().BeAfter(before);
    }

    [Fact]
    public async Task HandleAsync_NomesRepetidosNaMesmaCompra_ContamUmaVez()
    {
        // "café" e "Café" na mesma nota: uma única linha de histórico, sem colidir no índice único.
        _historyMock.Setup(r => r.FindOneAsync(It.IsAny<System.Linq.Expressions.Expression<Func<PurchaseHistory, bool>>>(), It.IsAny<System.Threading.CancellationToken>()))
            .ReturnsAsync((PurchaseHistory?)null);
        var sut = CreateSut();

        await sut.HandleAsync(Purchased("profile-1", "café", "Café", "CAFÉ "));

        _historyMock.Verify(r => r.CreateAsync(It.IsAny<PurchaseHistory>(), It.IsAny<System.Threading.CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task HandleAsync_VariosItens_GravaCadaUm()
    {
        _historyMock.Setup(r => r.FindOneAsync(It.IsAny<System.Linq.Expressions.Expression<Func<PurchaseHistory, bool>>>(), It.IsAny<System.Threading.CancellationToken>()))
            .ReturnsAsync((PurchaseHistory?)null);
        var sut = CreateSut();

        await sut.HandleAsync(Purchased("profile-1", "Feijão", "Arroz"));

        _historyMock.Verify(r => r.CreateAsync(It.Is<PurchaseHistory>(h => h.Name == "Feijão"), It.IsAny<System.Threading.CancellationToken>()), Times.Once);
        _historyMock.Verify(r => r.CreateAsync(It.Is<PurchaseHistory>(h => h.Name == "Arroz"), It.IsAny<System.Threading.CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task HandleAsync_FalhaNoHistorico_NaoRelancaExcecao()
    {
        _historyMock.Setup(r => r.FindOneAsync(It.IsAny<System.Linq.Expressions.Expression<Func<PurchaseHistory, bool>>>(), It.IsAny<System.Threading.CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("DB error"));
        var sut = CreateSut();

        var act = () => sut.HandleAsync(Purchased("profile-1", "Maçã"));

        await act.Should().NotThrowAsync();
    }
}
