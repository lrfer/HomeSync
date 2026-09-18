using System.Net;
using System.Net.Http.Json;
using System.Threading.Channels;
using FluentAssertions;
using HomeSync.Api.DTOs;
using HomeSync.Api.DTOs.Responses;
using HomeSync.Api.Models;
using Microsoft.AspNetCore.SignalR.Client;

namespace HomeSync.Api.Tests.Integration;

/// <summary>
/// Compras simultâneas de ponta a ponta: API real, SignalR real, vários compradores conectados.
///
/// Cobre o que os testes de unidade do hub (tudo mockado) não alcançam: o aviso sair DEPOIS da
/// gravação e chegar em quem está na mesma família — e em NINGUÉM de outra família.
/// </summary>
[Collection("Integration")]
public class RealtimeShoppingSyncTests : IAsyncLifetime
{
    private static readonly TimeSpan Espera = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan Silencio = TimeSpan.FromMilliseconds(1500);

    private readonly IntegrationTestFixture _fixture;
    private HomeSyncApiFactory _api = null!;
    private readonly List<Comprador> _compradores = new();

    public RealtimeShoppingSyncTests(IntegrationTestFixture fixture)
    {
        _fixture = fixture;
    }

    public Task InitializeAsync()
    {
        _api = new HomeSyncApiFactory(_fixture);
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        foreach (var c in _compradores) await c.DisposeAsync();
        await _api.DisposeAsync();
    }

    /// <summary>Uma pessoa com a tela de compras aberta: HTTP para agir, SignalR para ouvir.</summary>
    private sealed class Comprador : IAsyncDisposable
    {
        public required User User { get; init; }
        public required HttpClient Http { get; init; }
        public required HubConnection Hub { get; init; }
        public Channel<ShoppingChangeNotification> Mudancas { get; } = Channel.CreateUnbounded<ShoppingChangeNotification>();
        public Channel<(string UserId, string UserName, bool NaTelaDeCompras)> Presencas { get; } =
            Channel.CreateUnbounded<(string, string, bool)>();

        public async Task<ShoppingChangeNotification> EsperarMudancaAsync(Func<ShoppingChangeNotification, bool> criterio)
        {
            using var cts = new CancellationTokenSource(Espera);
            while (true)
            {
                var mudanca = await Mudancas.Reader.ReadAsync(cts.Token);
                if (criterio(mudanca)) return mudanca;
            }
        }

        /// <summary>Nada chega dentro da janela — prova negativa para isolamento entre famílias.</summary>
        public async Task NadaDeveChegarAsync()
        {
            await Task.Delay(Silencio);
            Mudancas.Reader.TryRead(out var mudanca).Should().BeFalse($"não deveria receber {mudanca?.Action} de outra família");
            Presencas.Reader.TryRead(out _).Should().BeFalse("não deveria ver presença de outra família");
        }

        public async ValueTask DisposeAsync()
        {
            await Hub.DisposeAsync();
            Http.Dispose();
        }
    }

    private async Task<Comprador> ConectarAsync(User user, string grupo)
    {
        var comprador = new Comprador { User = user, Http = _api.ClienteHttp(user), Hub = _api.ConexaoSignalR(user) };
        comprador.Hub.On<ShoppingChangeNotification>("ShoppingUpdated", m => comprador.Mudancas.Writer.TryWrite(m));
        comprador.Hub.On<string, string, bool>("UserPresenceUpdated",
            (id, nome, naTela) => comprador.Presencas.Writer.TryWrite((id, nome, naTela)));

        await comprador.Hub.StartAsync();
        await comprador.Hub.InvokeAsync("JoinFamilyGroup", grupo);
        _compradores.Add(comprador);
        return comprador;
    }

    /// <summary>Ana e Bruno na mesma casa; Carla em outra. Todos com a tela aberta.</summary>
    private async Task<(Comprador Ana, Comprador Bruno, Comprador Carla, string CasaAna)> DuasCasasAsync()
    {
        var ana = HomeSyncApiFactory.NovoUsuario("Ana");
        var bruno = HomeSyncApiFactory.NovoUsuario("Bruno");
        var carla = HomeSyncApiFactory.NovoUsuario("Carla");
        var casaAna = await _api.CriarFamiliaAsync(ana, bruno);
        var casaCarla = await _api.CriarFamiliaAsync(carla);

        return (await ConectarAsync(ana, casaAna), await ConectarAsync(bruno, casaAna), await ConectarAsync(carla, casaCarla), casaAna);
    }

    private static async Task<ShoppingItemDto> CriarItemAsync(Comprador quem, string nome, decimal? preco = null)
    {
        var resposta = await quem.Http.PostAsJsonAsync("api/v1/shopping",
            new ShoppingItemDto { Name = nome, Quantity = 1, Unit = "un", Price = preco });
        resposta.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await resposta.Content.ReadFromJsonAsync<ShoppingItemDto>())!;
    }

    private static Task<HttpResponseMessage> MarcarAsync(Comprador quem, string itemId, bool marcado = true) =>
        quem.Http.PatchAsJsonAsync($"api/v1/shopping/{itemId}/check", new { isChecked = marcado });

    private static async Task<List<ShoppingItemDto>> ListaAsync(Comprador quem) =>
        (await quem.Http.GetFromJsonAsync<List<ShoppingItemDto>>("api/v1/shopping"))!;

    [Fact]
    public async Task MarcarItem_AvisaOutroMembro_ComItemEAutor_EOEstadoJaEstaGravado()
    {
        var (ana, bruno, _, _) = await DuasCasasAsync();
        var arroz = await CriarItemAsync(ana, "Arroz");
        (await bruno.EsperarMudancaAsync(m => m.Action == "created")).ItemId.Should().Be(arroz.Id);

        (await MarcarAsync(ana, arroz.Id!)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var aviso = await bruno.EsperarMudancaAsync(m => m.Action == "updated" && m.ItemId == arroz.Id);
        aviso.UserId.Should().Be(ana.User.Id, "o aviso diz QUEM marcou");
        // Quando o aviso chega, recarregar já traz o dado novo (o broadcast sai depois do commit).
        (await ListaAsync(bruno)).Single(i => i.Id == arroz.Id).IsChecked.Should().BeTrue();
    }

    [Fact]
    public async Task OutraFamilia_NaoRecebeNada_NemTentandoEntrarNoGrupoAlheio()
    {
        var (ana, _, carla, casaAna) = await DuasCasasAsync();
        // Carla tenta ouvir a casa da Ana — o hub recusa em silêncio (não é membro).
        await carla.Hub.InvokeAsync("JoinFamilyGroup", casaAna);

        var feijao = await CriarItemAsync(ana, "Feijão");
        await MarcarAsync(ana, feijao.Id!);
        await ana.Hub.InvokeAsync("NotifyPresence", casaAna, ana.User.Id, ana.User.Name, true);

        await carla.NadaDeveChegarAsync();
        (await ListaAsync(carla)).Should().NotContain(i => i.Id == feijao.Id, "a lista de outra casa não vaza");
    }

    [Fact]
    public async Task Presenca_ChegaParaAFamilia_ENaoAceitaIdentidadeForjada()
    {
        var (ana, bruno, _, casaAna) = await DuasCasasAsync();

        await ana.Hub.InvokeAsync("NotifyPresence", casaAna, ana.User.Id, ana.User.Name, true);
        using (var cts = new CancellationTokenSource(Espera))
        {
            var presenca = await bruno.Presencas.Reader.ReadAsync(cts.Token);
            presenca.Should().Be((ana.User.Id!, ana.User.Name, true));
        }

        // Ana tenta anunciar presença COMO Bruno: o hub só aceita o próprio id do token.
        await ana.Hub.InvokeAsync("NotifyPresence", casaAna, bruno.User.Id, bruno.User.Name, true);
        await Task.Delay(Silencio);
        bruno.Presencas.Reader.TryRead(out _).Should().BeFalse();
    }

    [Fact]
    public async Task DoisCompradoresMarcandoAoMesmoTempo_NenhumErro_ETodosOsItensFicamMarcados()
    {
        var (ana, bruno, _, _) = await DuasCasasAsync();
        var itens = new List<ShoppingItemDto>();
        for (int i = 0; i < 10; i++) itens.Add(await CriarItemAsync(ana, $"Item {i}"));

        // Cada um pega metade, e os dois marcam o PRIMEIRO item ao mesmo tempo.
        var marcacoes = itens.Select((item, i) => MarcarAsync(i % 2 == 0 ? ana : bruno, item.Id!))
            .Append(MarcarAsync(bruno, itens[0].Id!))
            .ToList();
        var respostas = await Task.WhenAll(marcacoes);

        respostas.Should().OnlyContain(r => r.StatusCode == HttpStatusCode.NoContent, "concorrência não pode virar erro 500");
        (await ListaAsync(ana)).Where(i => itens.Any(x => x.Id == i.Id)).Should().OnlyContain(i => i.IsChecked);
    }

    /// <summary>
    /// R24-B1: Bruno marca; Ana, com a tela ainda sem o aviso, edita o preço (PUT com
    /// IsChecked=false). Antes a edição DESMARCAVA o item em silêncio.
    /// </summary>
    [Fact]
    public async Task EdicaoComTelaDesatualizada_NaoDesmarcaItemQueOutroMarcou()
    {
        var (ana, bruno, _, _) = await DuasCasasAsync();
        var leite = await CriarItemAsync(ana, "Leite", preco: 4.50m);
        var telaDaAna = leite; // retrato tirado ANTES da marcação do Bruno

        (await MarcarAsync(bruno, leite.Id!)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        telaDaAna.Price = 5.20m;
        telaDaAna.IsChecked = false;
        (await ana.Http.PutAsJsonAsync($"api/v1/shopping/{leite.Id}", telaDaAna)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var final = (await ListaAsync(bruno)).Single(i => i.Id == leite.Id);
        final.IsChecked.Should().BeTrue("a marcação do Bruno sobrevive à edição da Ana");
        final.Price.Should().Be(5.20m, "e a edição de preço da Ana também vale");
    }

    [Fact]
    public async Task FinalizarCompra_AvisaQuemAindaEstaComprando()
    {
        var (ana, bruno, _, _) = await DuasCasasAsync();
        var cafe = await CriarItemAsync(ana, "Café");
        await MarcarAsync(ana, cafe.Id!);

        (await ana.Http.PostAsJsonAsync("api/v1/shopping/finish", new { checkedIds = new[] { cafe.Id } }))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        var aviso = await bruno.EsperarMudancaAsync(m => m.Action == "finished");
        aviso.UserId.Should().Be(ana.User.Id);
        (await ListaAsync(bruno)).Should().NotContain(i => i.Id == cafe.Id, "item comprado sai da lista de todos");
    }
}
