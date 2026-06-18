using FluentAssertions;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Repositories.Specifications;
using HomeSync.Api.Services;
using Moq;

namespace HomeSync.Api.Tests.Services;

public class OcrSanitizerServiceTests
{
    private readonly Mock<IRepository<PantryItem>> _repoMock = new();

    private OcrSanitizerService CriarSut() => new(_repoMock.Object);

    // ──── Parsing de unidades ────

    [Fact]
    public async Task SanitiseAsync_NomeComGrama_ExtraiQtyEUnit()
    {
        var sut = CriarSut();

        var resultado = await sut.SanitiseAsync("arroz 500 g", null, null);

        resultado.Name.Should().Be("arroz");
        resultado.Quantity.Should().BeApproximately(500, 0.001);
        resultado.Unit.Should().Be("g");
    }

    [Fact]
    public async Task SanitiseAsync_NomeComKg_ConverteParaGramas()
    {
        var sut = CriarSut();

        var resultado = await sut.SanitiseAsync("feijão 1 kg", null, null);

        resultado.Name.Should().Be("feijão");
        resultado.Quantity.Should().BeApproximately(1000, 0.001);
        resultado.Unit.Should().Be("g");
    }

    [Fact]
    public async Task SanitiseAsync_NomeComLitro_ConverteParaMl()
    {
        var sut = CriarSut();

        var resultado = await sut.SanitiseAsync("leite 2 l", null, null);

        resultado.Name.Should().Be("leite");
        resultado.Quantity.Should().BeApproximately(2000, 0.001);
        resultado.Unit.Should().Be("ml");
    }

    [Fact]
    public async Task SanitiseAsync_NomeComMl_MantemMl()
    {
        var sut = CriarSut();

        var resultado = await sut.SanitiseAsync("suco 500 ml", null, null);

        resultado.Name.Should().Be("suco");
        resultado.Quantity.Should().BeApproximately(500, 0.001);
        resultado.Unit.Should().Be("ml");
    }

    [Fact]
    public async Task SanitiseAsync_NomeComUnidadeSemConversao_ExtraiQty()
    {
        var sut = CriarSut();

        var resultado = await sut.SanitiseAsync("caixa 3 un", null, null);

        resultado.Name.Should().Be("caixa");
        resultado.Quantity.Should().BeApproximately(3, 0.001);
        resultado.Unit.Should().Be("un");
    }

    // ──── Regex reversa (número no final sem unidade) ────

    [Fact]
    public async Task SanitiseAsync_NomeSeguridoDeNumero_ExtraiQtyComUnidadeUn()
    {
        var sut = CriarSut();

        var resultado = await sut.SanitiseAsync("ovos 12", null, null);

        resultado.Name.Should().Be("ovos");
        resultado.Quantity.Should().BeApproximately(12, 0.001);
        resultado.Unit.Should().Be("un");
    }

    // ──── Nome sem número ────

    [Fact]
    public async Task SanitiseAsync_NomeSemNumero_RetornaQty1EUnidadeUn()
    {
        var sut = CriarSut();

        var resultado = await sut.SanitiseAsync("sal", null, null);

        resultado.Name.Should().Be("sal");
        resultado.Quantity.Should().BeApproximately(1.0, 0.001);
        resultado.Unit.Should().Be("un");
    }

    // ──── Normalização ────

    [Fact]
    public async Task SanitiseAsync_EntradaMaiuscula_NormalizaParaMinusculo()
    {
        var sut = CriarSut();

        var resultado = await sut.SanitiseAsync("ARROZ 500 G", null, null);

        resultado.Name.Should().Be("arroz");
    }

    [Fact]
    public async Task SanitiseAsync_EntradaComVirgula_ParseaComoDecimal()
    {
        var sut = CriarSut();

        var resultado = await sut.SanitiseAsync("farinha 1,5 kg", null, null);

        resultado.Quantity.Should().BeApproximately(1500, 0.001);
        resultado.Unit.Should().Be("g");
    }

    // ──── Preço preservado ────

    [Fact]
    public async Task SanitiseAsync_ComPreco_PreservaNaResposta()
    {
        var sut = CriarSut();

        var resultado = await sut.SanitiseAsync("arroz 1 kg", 12.90, null);

        resultado.Price.Should().BeApproximately(12.90, 0.001);
    }

    // ──── Sem profileId — não consulta repositório ────

    [Fact]
    public async Task SanitiseAsync_SemProfileId_NaoChamaRepositorio()
    {
        var sut = CriarSut();

        await sut.SanitiseAsync("leite 1 l", null, null);

        _repoMock.Verify(
            r => r.FindAsync(It.IsAny<ISpecification<PantryItem>>()),
            Times.Never);
    }

    // ──── Resolução de entidades via repositório ────

    [Fact]
    public async Task SanitiseAsync_MatchExatoNoPantry_UsaNomeEUnidadeDoItem()
    {
        var item = new PantryItem { Name = "Leite Condensado", Unit = "ml" };
        _repoMock
            .Setup(r => r.FindAsync(It.IsAny<ISpecification<PantryItem>>()))
            .ReturnsAsync([item]);

        var sut = CriarSut();

        var resultado = await sut.SanitiseAsync("leite condensado", null, "profile-1");

        resultado.Name.Should().Be("Leite Condensado");
        resultado.Unit.Should().Be("ml");
    }

    [Fact]
    public async Task SanitiseAsync_MatchViaPatterns_UsaNomeDoItem()
    {
        var item = new PantryItem { Name = "Leite Integral", Unit = "ml", MatchPatterns = ["leite tipo a", "leite longa vida"] };
        _repoMock
            .Setup(r => r.FindAsync(It.IsAny<ISpecification<PantryItem>>()))
            .ReturnsAsync([item]);

        var sut = CriarSut();

        var resultado = await sut.SanitiseAsync("leite tipo a", null, "profile-1");

        resultado.Name.Should().Be("Leite Integral");
    }

    [Fact]
    public async Task SanitiseAsync_SemMatchNoPantry_MantemNomeOriginal()
    {
        _repoMock
            .Setup(r => r.FindAsync(It.IsAny<ISpecification<PantryItem>>()))
            .ReturnsAsync([]);

        var sut = CriarSut();

        var resultado = await sut.SanitiseAsync("produto desconhecido", null, "profile-1");

        resultado.Name.Should().Be("produto desconhecido");
    }
}
