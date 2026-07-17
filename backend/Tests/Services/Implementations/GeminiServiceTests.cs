using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using HomeSync.Api.Exceptions;
using HomeSync.Api.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace HomeSync.Api.Tests.Services.Implementations;

// R19-A3: em produção, falha/ausência do Gemini vira 503 (ServiceUnavailableException) — nunca
// dados fabricados; cancelamento do usuário PROPAGA em qualquer ambiente (não degrada p/ mock).
public class GeminiServiceTests : IDisposable
{
    private readonly string? _envKeyOriginal;

    public GeminiServiceTests()
    {
        // O serviço prioriza a env var GOOGLE_API_KEY — neutraliza para os testes controlarem via config.
        _envKeyOriginal = Environment.GetEnvironmentVariable("GOOGLE_API_KEY");
        Environment.SetEnvironmentVariable("GOOGLE_API_KEY", null);
    }

    public void Dispose()
    {
        Environment.SetEnvironmentVariable("GOOGLE_API_KEY", _envKeyOriginal);
        GC.SuppressFinalize(this);
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly HttpStatusCode _status;
        private readonly string _body;

        public StubHandler(HttpStatusCode status, string body = "{}")
        {
            _status = status;
            _body = body;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(new HttpResponseMessage(_status)
            {
                Content = new StringContent(_body)
            });
        }
    }

    private static GeminiService CriarServico(string env, string? apiKey, HttpMessageHandler? handler = null)
    {
        var configValues = new Dictionary<string, string?>();
        if (apiKey != null) configValues["Google:ApiKey"] = apiKey;
        var config = new ConfigurationBuilder().AddInMemoryCollection(configValues).Build();

        var factory = new Mock<IHttpClientFactory>();
        factory.Setup(f => f.CreateClient(It.IsAny<string>()))
               .Returns(() => new HttpClient(handler ?? new StubHandler(HttpStatusCode.OK)));

        var userContext = new Mock<IUserContext>();
        userContext.Setup(u => u.ActiveProfileId).Returns("profile-1");

        var environment = new Mock<IHostEnvironment>();
        environment.Setup(e => e.EnvironmentName).Returns(env);

        return new GeminiService(config, factory.Object, userContext.Object, NullLogger<GeminiService>.Instance, environment.Object);
    }

    [Fact]
    public async Task ParseReceiptOcr_SemApiKey_EmProducao_Lanca503_NuncaMock()
    {
        var sut = CriarServico("Production", apiKey: null);

        var act = () => sut.ParseReceiptOcrAsync("imgbase64");

        await act.Should().ThrowAsync<ServiceUnavailableException>();
    }

    [Fact]
    public async Task ParseReceiptOcr_SemApiKey_EmDevelopment_RetornaMock()
    {
        var sut = CriarServico("Development", apiKey: null);

        var itens = await sut.ParseReceiptOcrAsync("imgbase64");

        itens.Should().NotBeEmpty(); // mock de desenvolvimento
    }

    [Fact]
    public async Task ParseProductOcr_SemApiKey_EmProducao_Lanca503()
    {
        var sut = CriarServico("Production", apiKey: null);

        var act = () => sut.ParseProductOcrAsync("imgbase64");

        await act.Should().ThrowAsync<ServiceUnavailableException>();
    }

    [Fact]
    public async Task ParseNutritionOcr_SemApiKey_EmProducao_Lanca503()
    {
        var sut = CriarServico("Production", apiKey: null);

        var act = () => sut.ParseNutritionOcrAsync("imgbase64");

        await act.Should().ThrowAsync<ServiceUnavailableException>();
    }

    [Fact]
    public async Task ParseReceiptOcr_ErroHttpNaoRetryavel_EmProducao_Lanca503()
    {
        // 400 não é retryável — falha imediata, sem esperar backoff.
        var sut = CriarServico("Production", apiKey: "fake-key", new StubHandler(HttpStatusCode.BadRequest));

        var act = () => sut.ParseReceiptOcrAsync("imgbase64");

        await act.Should().ThrowAsync<ServiceUnavailableException>();
    }

    [Fact]
    public async Task ParseReceiptOcr_CancelamentoDoUsuario_Propaga_MesmoEmDevelopment()
    {
        // R19-A3: antes, o catch genérico engolia o cancel e devolvia o mock ao usuário.
        var sut = CriarServico("Development", apiKey: "fake-key");
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var act = () => sut.ParseReceiptOcrAsync("imgbase64", cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task GenerateWeeklyMealPlan_SemApiKey_EmProducao_UsaFallbackComReceitasReais()
    {
        // Diferente dos OCRs, o fallback do plano NÃO fabrica dados — distribui as receitas
        // reais do usuário. Degradação legítima mesmo em produção.
        var sut = CriarServico("Production", apiKey: null);
        var receitas = new List<HomeSync.Api.Models.Recipe>
        {
            new() { Id = "r1", Title = "Sopa", Ingredients = new List<HomeSync.Api.Models.Ingredient>() }
        };

        var plano = await sut.GenerateWeeklyMealPlanAsync(receitas, new List<HomeSync.Api.Models.PantryItem>(), DateTime.UtcNow);

        plano.Entries.Should().NotBeEmpty();
        plano.Entries.Should().OnlyContain(e => e.RecipeId == "r1");
    }
}
