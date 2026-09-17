using FluentAssertions;
using HomeSync.Api.Features.Shopping.Services;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;
using Moq;
using System.Linq.Expressions;

namespace HomeSync.Api.Tests.Features.Shopping.Services;

public class PantryRestockServiceTests
{
    private readonly Mock<IRepository<PantryItem>> _pantryMock = new();
    private readonly Mock<IUnitConverterService> _converterMock = new();
    private readonly List<PantryItem> _created = new();

    public PantryRestockServiceTests()
    {
        _pantryMock.Setup(r => r.CreateAsync(It.IsAny<PantryItem>(), It.IsAny<CancellationToken>()))
            .Callback<PantryItem, CancellationToken>((p, _) => _created.Add(p))
            .Returns((PantryItem p, CancellationToken _) => Task.FromResult(p));
    }

    private PantryRestockService CreateSut() => new(_pantryMock.Object, _converterMock.Object);

    private void PantryHas(PantryItem? item) =>
        _pantryMock.Setup(r => r.FindOneAsync(It.IsAny<Expression<Func<PantryItem, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(item);

    [Theory]
    [InlineData("un", "unidade")]
    [InlineData("UN", "unidade")]
    [InlineData("unidades", "unidade")]
    [InlineData("", "unidade")]
    [InlineData("l", "L")]
    [InlineData("litros", "L")]
    [InlineData("KG", "kg")]
    [InlineData("gr", "g")]
    [InlineData("ml", "ml")]
    [InlineData("xícara", "xícara")]
    public void NormalizeUnit_UnificaGrafias(string input, string expected)
    {
        PantryRestockService.NormalizeUnit(input).Should().Be(expected);
    }

    [Fact]
    public async Task Restock_ItemNovo_CriaComUnidadeNormalizadaETipo()
    {
        PantryHas(null);

        await CreateSut().RestockAsync("profile-1", new[] { new RestockLine("Sabão", 2, "un", 9.9m, "Cleaning") });

        var item = _created.Should().ContainSingle().Subject;
        item.Name.Should().Be("Sabão");
        item.Unit.Should().Be("unidade");
        item.Type.Should().Be("Cleaning");
        item.Quantity.Should().Be(2);
        item.Price.Should().Be(9.9m);
        item.ProfileId.Should().Be("profile-1");
    }

    [Fact]
    public async Task Restock_ItemNovoSemTipo_ViraFood()
    {
        PantryHas(null);

        await CreateSut().RestockAsync("profile-1", new[] { new RestockLine("Arroz", 1, "kg", null, null) });

        _created.Single().Type.Should().Be("Food");
    }

    [Fact]
    public async Task Restock_ItemExistenteMesmaUnidade_SomaSemConverter()
    {
        var existing = new PantryItem { Id = "p1", Name = "Arroz", Quantity = 100, Unit = "g", ProfileId = "profile-1" };
        PantryHas(existing);

        await CreateSut().RestockAsync("profile-1", new[] { new RestockLine("arroz", 50, "g", null, null) });

        existing.Quantity.Should().Be(150);
        _converterMock.Verify(c => c.Convert(It.IsAny<string>(), It.IsAny<double>(), It.IsAny<string>(), It.IsAny<string>()), Times.Never);
        _pantryMock.Verify(r => r.Update("p1", existing), Times.Once);
    }

    [Fact]
    public async Task Restock_ItemExistenteUnidadeDiferente_ConverteAntesDeSomar()
    {
        // Despensa em g, compra em kg: 500 g + 1 kg tem de dar 1500 g, não 501.
        var existing = new PantryItem { Id = "p1", Name = "Feijão", Quantity = 500, Unit = "g", ProfileId = "profile-1" };
        PantryHas(existing);
        _converterMock.Setup(c => c.Convert("Feijão", 1, "kg", "g")).Returns(1000);

        await CreateSut().RestockAsync("profile-1", new[] { new RestockLine("Feijão", 1, "kg", null, null) });

        existing.Quantity.Should().Be(1500);
    }

    [Fact]
    public async Task Restock_UnVersusUnidade_NaoConverte()
    {
        var existing = new PantryItem { Id = "p1", Name = "Ovo", Quantity = 6, Unit = "unidade", ProfileId = "profile-1" };
        PantryHas(existing);

        await CreateSut().RestockAsync("profile-1", new[] { new RestockLine("Ovo", 12, "un", null, null) });

        existing.Quantity.Should().Be(18);
        _converterMock.Verify(c => c.Convert(It.IsAny<string>(), It.IsAny<double>(), It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task Restock_ConversorFalha_SomaNumeroCru()
    {
        var existing = new PantryItem { Id = "p1", Name = "Leite", Quantity = 1, Unit = "L", ProfileId = "profile-1" };
        PantryHas(existing);
        _converterMock.Setup(c => c.Convert(It.IsAny<string>(), It.IsAny<double>(), It.IsAny<string>(), It.IsAny<string>()))
            .Throws(new InvalidOperationException("sem densidade"));

        await CreateSut().RestockAsync("profile-1", new[] { new RestockLine("Leite", 2, "caixa", null, null) });

        existing.Quantity.Should().Be(3);
    }

    [Fact]
    public async Task Restock_PrecoZeroOuNulo_NaoSobrescreveOPrecoExistente()
    {
        var existing = new PantryItem { Id = "p1", Name = "Leite", Quantity = 1, Unit = "L", Price = 4.5m, ProfileId = "profile-1" };
        PantryHas(existing);

        await CreateSut().RestockAsync("profile-1", new[] { new RestockLine("Leite", 1, "L", 0m, null), new RestockLine("Leite", 1, "L", null, null) });

        existing.Price.Should().Be(4.5m);
    }

    [Fact]
    public async Task Restock_MesmoNomeDuasVezesNaMesmaChamada_CriaUmESomaNoOutro()
    {
        PantryHas(null);

        await CreateSut().RestockAsync("profile-1", new[]
        {
            new RestockLine("Arroz", 1, "kg", null, null),
            new RestockLine("arroz", 2, "kg", null, null),
        });

        _created.Should().ContainSingle().Which.Quantity.Should().Be(3);
    }

    [Fact]
    public async Task Deduct_ItemExistente_SubtraiComConversao_SemFicarNegativo()
    {
        var existing = new PantryItem { Id = "p1", Name = "Feijão", Quantity = 1500, Unit = "g", ProfileId = "profile-1" };
        PantryHas(existing);
        _converterMock.Setup(c => c.Convert("Feijão", 1, "kg", "g")).Returns(1000);

        await CreateSut().DeductAsync("profile-1", new[] { new RestockLine("Feijão", 1, "kg", null, null) });

        existing.Quantity.Should().Be(500);
        _pantryMock.Verify(r => r.Update("p1", existing), Times.Once);
    }

    [Fact]
    public async Task Deduct_MaisDoQueHa_TravaNoZero()
    {
        var existing = new PantryItem { Id = "p1", Name = "Leite", Quantity = 1, Unit = "L", ProfileId = "profile-1" };
        PantryHas(existing);

        await CreateSut().DeductAsync("profile-1", new[] { new RestockLine("Leite", 5, "L", null, null) });

        existing.Quantity.Should().Be(0);
    }

    [Fact]
    public async Task Deduct_ItemInexistente_Ignora()
    {
        PantryHas(null);

        await CreateSut().DeductAsync("profile-1", new[] { new RestockLine("Nada", 1, "un", null, null) });

        _pantryMock.Verify(r => r.Update(It.IsAny<string>(), It.IsAny<PantryItem>()), Times.Never);
        _created.Should().BeEmpty();
    }

    [Fact]
    public async Task Restock_LinhasInvalidas_SaoIgnoradas()
    {
        PantryHas(null);

        await CreateSut().RestockAsync("profile-1", new[]
        {
            new RestockLine("", 1, "kg", null, null),
            new RestockLine("Arroz", 0, "kg", null, null),
        });

        _created.Should().BeEmpty();
    }
}
