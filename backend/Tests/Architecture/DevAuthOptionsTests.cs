using FluentAssertions;
using HomeSync.Api.Architecture.Security;
using Microsoft.Extensions.Hosting;
using Moq;

namespace HomeSync.Api.Tests.Architecture;

/// <summary>
/// A rede de segurança dos atalhos de dev: qualquer um ligado fora de Development derruba a
/// aplicação no boot, em vez de subir com bypass de autenticação em silêncio.
/// </summary>
public class DevAuthOptionsTests
{
    private static IHostEnvironment Ambiente(string nome)
    {
        var env = new Mock<IHostEnvironment>();
        env.Setup(e => e.EnvironmentName).Returns(nome);
        return env.Object;
    }

    public static TheoryData<DevAuthOptions> CadaFlagSozinha => new()
    {
        new DevAuthOptions { AllowHeaderIdentity = true },
        new DevAuthOptions { AllowSelfSeed = true },
        new DevAuthOptions { AllowArbitraryActiveProfile = true },
    };

    [Theory]
    [MemberData(nameof(CadaFlagSozinha))]
    public void FlagLigadaEmProducao_Lanca(DevAuthOptions options)
    {
        var act = () => options.ThrowIfEnabledOutsideDevelopment(Ambiente(Environments.Production));
        act.Should().Throw<InvalidOperationException>().WithMessage("*DevAuth:*");
    }

    [Theory]
    [MemberData(nameof(CadaFlagSozinha))]
    public void FlagLigadaEmStaging_Lanca(DevAuthOptions options)
    {
        var act = () => options.ThrowIfEnabledOutsideDevelopment(Ambiente(Environments.Staging));
        act.Should().Throw<InvalidOperationException>();
    }

    [Theory]
    [MemberData(nameof(CadaFlagSozinha))]
    public void FlagLigadaEmDevelopment_Permite(DevAuthOptions options)
    {
        var act = () => options.ThrowIfEnabledOutsideDevelopment(Ambiente(Environments.Development));
        act.Should().NotThrow();
    }

    [Fact]
    public void TudoDesligado_PermiteEmQualquerAmbiente()
    {
        var act = () => new DevAuthOptions().ThrowIfEnabledOutsideDevelopment(Ambiente(Environments.Production));
        act.Should().NotThrow();
    }

    [Fact]
    public void Mensagem_ListaTodasAsFlagsLigadas()
    {
        var options = new DevAuthOptions { AllowHeaderIdentity = true, AllowSelfSeed = true };
        var act = () => options.ThrowIfEnabledOutsideDevelopment(Ambiente(Environments.Production));
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*AllowHeaderIdentity*")
            .And.Message.Should().Contain("AllowSelfSeed");
    }
}
