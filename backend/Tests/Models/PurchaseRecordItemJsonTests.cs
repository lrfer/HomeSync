using System.Text.Json;
using FluentAssertions;
using HomeSync.Api.Models;

// Namespace .Domain (e não .Models) de propósito: um namespace `HomeSync.Api.Tests.Models`
// sombreia o `Models` do app dentro de todo o projeto de testes, e referências como
// `Models.CacheKeys` deixam de compilar.
namespace HomeSync.Api.Tests.Domain;

/// <summary>
/// A migração <c>PurchaseRecords</c> monta o JSON dos itens em SQL cru (json_build_object), fora
/// do alcance do serializador. Como o System.Text.Json desserializa de forma CASE-SENSITIVE por
/// padrão, uma chave em caixa errada não daria erro nenhum — produziria itens com todos os campos
/// zerados, e o histórico de gastos apareceria como uma lista de itens em branco.
/// Este teste congela o contrato exato daquele SQL.
/// </summary>
public class PurchaseRecordItemJsonTests
{
    /// <summary>Cópia fiel do formato emitido pelo json_build_object da migração.</summary>
    private const string BackfillJson = """
        [
            {
                "Name": "banana prata",
                "Unit": "un",
                "Price": 12.34,
                "Quantity": 16,
                "WasPlanned": true,
                "SourceShoppingItemId": "f2071b4d-f4b2-48d2-8fb5-d2a0e9a9d3c6"
            }
        ]
        """;

    [Fact]
    public void JsonDoBackfill_EhLidoComTodosOsCamposPreenchidos()
    {
        var items = JsonSerializer.Deserialize<List<PurchaseRecordItem>>(BackfillJson);

        items.Should().ContainSingle();
        var item = items![0];
        item.Name.Should().Be("banana prata");
        item.Unit.Should().Be("un");
        item.Price.Should().Be(12.34m);
        item.Quantity.Should().Be(16);
        item.WasPlanned.Should().BeTrue();
        item.SourceShoppingItemId.Should().Be("f2071b4d-f4b2-48d2-8fb5-d2a0e9a9d3c6");
    }

    [Fact]
    public void PrecoNulo_ViraItemSemPreco_NaoZero()
    {
        var items = JsonSerializer.Deserialize<List<PurchaseRecordItem>>(
            """[{"Name":"sal","Unit":"un","Price":null,"Quantity":1,"WasPlanned":true,"SourceShoppingItemId":null}]""");

        items![0].Price.Should().BeNull();
    }

    [Fact]
    public void IdaEVolta_PeloSerializador_PreservaOsCampos()
    {
        var original = new List<PurchaseRecordItem>
        {
            new() { Name = "café", Quantity = 0.5, Unit = "kg", Price = 21.90m, WasPlanned = false, SourceShoppingItemId = null },
        };

        var roundTripped = JsonSerializer.Deserialize<List<PurchaseRecordItem>>(JsonSerializer.Serialize(original));

        roundTripped.Should().BeEquivalentTo(original);
    }
}
