using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using HomeSync.Api.DTOs.Responses;
using HomeSync.Api.Models;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using HomeSync.Api.Repositories;

namespace HomeSync.Api.Tests.Integration;

/// <summary>
/// Compra conjunta sob CONCORRÊNCIA REAL: duas pessoas da mesma casa agindo ao mesmo tempo contra
/// a API inteira (requisições paralelas, Postgres de verdade).
///
/// O que se procura aqui não é erro de tela, é dado errado em silêncio: despensa abastecida duas
/// vezes, gasto contado em dobro, item ressuscitado, tag duplicada.
/// </summary>
[Collection("Integration")]
public class ConcurrentShoppingIntegrationTests : IAsyncLifetime
{
    private readonly IntegrationTestFixture _fixture;
    private HomeSyncApiFactory _api = null!;
    private HttpClient _ana = null!;
    private HttpClient _bruno = null!;
    private string _perfil = null!;

    public ConcurrentShoppingIntegrationTests(IntegrationTestFixture fixture)
    {
        _fixture = fixture;
    }

    public async Task InitializeAsync()
    {
        _api = new HomeSyncApiFactory(_fixture);
        var ana = HomeSyncApiFactory.NovoUsuario("Ana");
        var bruno = HomeSyncApiFactory.NovoUsuario("Bruno");
        _perfil = await _api.CriarFamiliaAsync(ana, bruno);
        _ana = _api.ClienteHttp(ana);
        _bruno = _api.ClienteHttp(bruno);
    }

    public async Task DisposeAsync()
    {
        _ana.Dispose();
        _bruno.Dispose();
        await _api.DisposeAsync();
    }

    private static async Task<ShoppingItemDto> CriarAsync(HttpClient quem, string nome, decimal preco, double qtd = 2, string? tagPath = null)
    {
        var resposta = await quem.PostAsJsonAsync("api/v1/shopping",
            new ShoppingItemDto { Name = nome, Quantity = qtd, Unit = "un", Price = preco, TagPath = tagPath });
        resposta.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await resposta.Content.ReadFromJsonAsync<ShoppingItemDto>())!;
    }

    private static Task<HttpResponseMessage> MarcarAsync(HttpClient quem, string id) =>
        quem.PatchAsJsonAsync($"api/v1/shopping/{id}/check", new { isChecked = true });

    private static Task<HttpResponseMessage> FinalizarAsync(HttpClient quem, params string[] ids) =>
        quem.PostAsJsonAsync("api/v1/shopping/finish", new { checkedIds = ids });

    private async Task<List<PantryItem>> DespensaAsync(string nome)
    {
        using var scope = _api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.PantryItems.AsNoTracking()
            .Where(p => p.ProfileId == _perfil && p.Name.ToLower() == nome.ToLower()).ToListAsync();
    }

    /// <summary>
    /// O caso que mais dói: os dois apertam "finalizar" ao mesmo tempo (ou alguém toca duas vezes).
    /// Cada finalização abastece a despensa e grava um registro de gasto — rodar duas vezes
    /// duplicaria as duas coisas sem nenhum erro visível.
    /// </summary>
    [Fact]
    public async Task DoisFinalizandoAoMesmoTempo_AbastecemADespensaUmaVezSo_ESemGastoEmDobro()
    {
        var nome = $"arroz-{Guid.NewGuid():N}";
        var item = await CriarAsync(_ana, nome, preco: 10m, qtd: 3);
        await MarcarAsync(_ana, item.Id!);

        var respostas = await Task.WhenAll(FinalizarAsync(_ana, item.Id!), FinalizarAsync(_bruno, item.Id!));

        respostas.Should().NotContain(r => (int)r.StatusCode >= 500, "concorrência não pode virar erro do servidor");
        respostas.Should().Contain(r => r.StatusCode == HttpStatusCode.NoContent, "uma das duas finaliza de fato");

        var naDespensa = await DespensaAsync(nome);
        naDespensa.Should().ContainSingle();
        naDespensa[0].Quantity.Should().Be(3, "abastecer duas vezes deixaria 6");

        using var scope = _api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var compras = await db.PurchaseRecords.AsNoTracking()
            .Where(p => p.ProfileId == _perfil).ToListAsync();
        compras.Should().ContainSingle("dois registros contariam o mesmo gasto duas vezes");
        (await db.ShoppingItems.AsNoTracking().AnyAsync(s => s.Id == item.Id)).Should().BeFalse();
    }

    /// <summary>
    /// Ana finaliza enquanto Bruno marca outro item. O item do Bruno não pode sumir junto: ele
    /// não estava na lista de comprados que a Ana enviou.
    /// </summary>
    [Fact]
    public async Task FinalizarEnquantoOOutroMarca_NaoLevaOItemDoOutroJunto()
    {
        var daAna = await CriarAsync(_ana, $"feijao-{Guid.NewGuid():N}", 8m);
        var doBruno = await CriarAsync(_ana, $"cafe-{Guid.NewGuid():N}", 20m);
        await MarcarAsync(_ana, daAna.Id!);

        var (finalizar, marcar) = (FinalizarAsync(_ana, daAna.Id!), MarcarAsync(_bruno, doBruno.Id!));
        await Task.WhenAll(finalizar, marcar);

        (await finalizar).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await marcar).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var lista = (await _bruno.GetFromJsonAsync<List<ShoppingItemDto>>("api/v1/shopping"))!;
        lista.Should().ContainSingle(i => i.Id == doBruno.Id).Which.IsChecked.Should().BeTrue();
        lista.Should().NotContain(i => i.Id == daAna.Id);
    }

    /// <summary>
    /// Os dois editam o MESMO item ao mesmo tempo. Last-write-wins é aceitável; o que não pode é
    /// erro 500 nem um item com mistura dos dois lados (preço de um, nome do outro).
    /// </summary>
    [Fact]
    public async Task DoisEditandoOMesmoItem_TerminamComUmEstadoCoerente()
    {
        var item = await CriarAsync(_ana, $"leite-{Guid.NewGuid():N}", 5m);

        var doAna = new ShoppingItemDto { Id = item.Id, Name = "Leite Integral", Quantity = 1, Unit = "L", Price = 7m };
        var doBruno = new ShoppingItemDto { Id = item.Id, Name = "Leite Desnatado", Quantity = 2, Unit = "L", Price = 9m };

        var respostas = await Task.WhenAll(
            _ana.PutAsJsonAsync($"api/v1/shopping/{item.Id}", doAna),
            _bruno.PutAsJsonAsync($"api/v1/shopping/{item.Id}", doBruno));

        respostas.Should().NotContain(r => (int)r.StatusCode >= 500);

        var final = (await _ana.GetFromJsonAsync<List<ShoppingItemDto>>("api/v1/shopping"))!.Single(i => i.Id == item.Id);
        var coerente = (final.Name == "Leite Integral" && final.Price == 7m && final.Quantity == 1)
                    || (final.Name == "Leite Desnatado" && final.Price == 9m && final.Quantity == 2);
        coerente.Should().BeTrue($"o item ficou misturado: {final.Name} / {final.Price} / {final.Quantity}");
    }

    /// <summary>
    /// Dois itens criados ao mesmo tempo com a MESMA tag nova. A tag tem índice único por
    /// (perfil, escopo, pai, nome) — criar as duas de uma vez não pode estourar nem duplicar.
    /// </summary>
    [Fact]
    public async Task DoisCriandoItemComAMesmaTagNova_NaoDuplicamATag()
    {
        var tag = $"Limpeza-{Guid.NewGuid():N}";

        var respostas = await Task.WhenAll(
            _ana.PostAsJsonAsync("api/v1/shopping", new ShoppingItemDto { Name = "Sabão", Quantity = 1, Unit = "un", TagPath = tag }),
            _bruno.PostAsJsonAsync("api/v1/shopping", new ShoppingItemDto { Name = "Detergente", Quantity = 1, Unit = "un", TagPath = tag }));

        respostas.Should().NotContain(r => (int)r.StatusCode >= 500);

        using var scope = _api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var tags = await db.Tags.AsNoTracking().Where(t => t.ProfileId == _perfil && t.Name == tag).ToListAsync();
        tags.Should().HaveCountLessThanOrEqualTo(1, "a mesma tag não pode existir duas vezes no perfil");
    }

    /// <summary>
    /// Marcar o mesmo item ao mesmo tempo (os dois acham que estão comprando aquilo).
    /// É idempotente por definição: tem de acabar marcado, sem erro.
    /// </summary>
    [Fact]
    public async Task DoisMarcandoOMesmoItem_FicaMarcadoSemErro()
    {
        var item = await CriarAsync(_ana, $"acucar-{Guid.NewGuid():N}", 4m);

        var respostas = await Task.WhenAll(MarcarAsync(_ana, item.Id!), MarcarAsync(_bruno, item.Id!));

        respostas.Should().NotContain(r => (int)r.StatusCode >= 500);
        (await _ana.GetFromJsonAsync<List<ShoppingItemDto>>("api/v1/shopping"))!
            .Single(i => i.Id == item.Id).IsChecked.Should().BeTrue();
    }
}
