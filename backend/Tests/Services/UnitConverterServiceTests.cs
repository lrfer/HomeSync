using FluentAssertions;
using HomeSync.Api.Services;
using Microsoft.Extensions.Options;
using Moq;

namespace HomeSync.Api.Tests.Services;

public class UnitConverterServiceTests
{
    private readonly UnitConverterService _sut;

    public UnitConverterServiceTests()
    {
        var optionsMock = new Mock<IOptions<UnitConverterService.DensityConfig>>();
        optionsMock.Setup(o => o.Value).Returns(new UnitConverterService.DensityConfig());
        _sut = new UnitConverterService(optionsMock.Object);
    }

    // Mesma unidade — retorno direto
    [Fact]
    public void Convert_MesmaUnidade_RetornaQuantidadeOriginal()
    {
        var result = _sut.Convert("arroz", 500, "g", "g");
        result.Should().Be(500);
    }

    // Massa para massa
    [Fact]
    public void Convert_GramasParaKilograma_DivideP1000()
    {
        var result = _sut.Convert("arroz", 1000, "g", "kg");
        result.Should().BeApproximately(1.0, 0.001);
    }

    [Fact]
    public void Convert_KilogramaParaGramas_MultiplicaPor1000()
    {
        var result = _sut.Convert("frango", 2, "kg", "g");
        result.Should().BeApproximately(2000, 0.001);
    }

    // Volume para volume
    [Fact]
    public void Convert_MlParaLitro_DivideP1000()
    {
        var result = _sut.Convert("leite", 500, "ml", "l");
        result.Should().BeApproximately(0.5, 0.001);
    }

    [Fact]
    public void Convert_LitroParaMl_MultiplicaPor1000()
    {
        var result = _sut.Convert("água", 1.5, "litro", "ml");
        result.Should().BeApproximately(1500, 0.001);
    }

    // Unidades culinárias → métrico com densidade conhecida
    [Fact]
    public void Convert_XicaraParaGramas_UsaDensidadeFarinha()
    {
        // farinha: 1 xícara = 120g
        var result = _sut.Convert("farinha de trigo", 2, "xícara", "g");
        result.Should().BeApproximately(240, 0.001);
    }

    [Fact]
    public void Convert_ColherSopaParaGramas_UsaDensidadeAcucar()
    {
        // acucar: 1 colher de sopa = 12.5g
        var result = _sut.Convert("açúcar", 4, "colher de sopa", "g");
        result.Should().BeApproximately(50, 0.001);
    }

    [Fact]
    public void Convert_ColherChaParaGramas_UsaDensidadeAcucar()
    {
        // acucar tbsp=12.5 → tsp=12.5/3≈4.17
        var result = _sut.Convert("açúcar", 3, "colher de chá", "g");
        result.Should().BeApproximately(3 * (12.5 / 3.0), 0.01);
    }

    // Ingrediente sem densidade conhecida usa fallback
    [Fact]
    public void Convert_XicaraParaGramas_IngredienteDesconhecidoUsaFallback()
    {
        // fallback: density.CupGrams == 0 → usa 200
        var result = _sut.Convert("quinoa exótica", 1, "xícara", "g");
        result.Should().BeApproximately(200, 0.001);
    }

    // Métrico → unidade culinária
    [Fact]
    public void Convert_GramasParaXicara_Manteiga()
    {
        // manteiga: 1 xícara = 225g → 450g = 2 xícaras
        var result = _sut.Convert("manteiga", 450, "g", "xícara");
        result.Should().BeApproximately(2.0, 0.01);
    }

    // R21-B5: copo (200ml) usa densidade (antes caía no return 0 → tratava 200ml como 200g).
    [Fact]
    public void Convert_CopoParaGramas_Farinha_UsaDensidade()
    {
        // farinha: CupGrams=120 (por 240ml). Copo=200ml → 120 * 200/240 = 100g.
        var result = _sut.Convert("farinha", 1, "copo", "g");
        result.Should().BeApproximately(100, 0.001);
    }

    [Fact]
    public void Convert_CopoParaGramas_IngredienteDesconhecido_UsaFallback200()
    {
        var result = _sut.Convert("ingrediente misterioso", 1, "copo", "g");
        result.Should().BeApproximately(200, 0.001);
    }

    // R21-B5: colher de sobremesa (10ml) usa densidade (antes caía no return 0).
    [Fact]
    public void Convert_ColherDeSobremesaParaGramas_Acucar_UsaDensidade()
    {
        // açúcar: TbspGrams=12.5 (por 15ml). Sobremesa=10ml → 12.5 * 10/15 ≈ 8.33g.
        var result = _sut.Convert("açúcar", 1, "colher de sobremesa", "g");
        result.Should().BeApproximately(12.5 * (10.0 / 15.0), 0.001);
    }

    // R21-B6: chave acentuada ("açúcar") continua funcionando via RemoveDiacritics → "acucar".
    [Fact]
    public void Convert_IngredienteAcentuado_NormalizaParaDensidadeCorreta()
    {
        // "açúcar" → "acucar" (CupGrams=200). 2 xícaras = 400g.
        var result = _sut.Convert("açúcar", 400, "g", "xícara");
        result.Should().BeApproximately(2.0, 0.01);
    }
}
