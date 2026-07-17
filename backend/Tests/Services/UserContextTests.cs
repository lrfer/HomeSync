using System.Security.Claims;
using FluentAssertions;
using HomeSync.Api.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Moq;

namespace HomeSync.Api.Tests.Services;

public class UserContextTests
{
    private static UserContext CriarContexto(ClaimsPrincipal? principal = null, string? activeProfileIdHeader = null, string env = "Production")
    {
        var httpContext = new DefaultHttpContext();

        if (principal != null)
            httpContext.User = principal;

        if (activeProfileIdHeader != null)
            httpContext.Request.Headers["X-Active-Profile-Id"] = activeProfileIdHeader;

        var accessor = new Mock<IHttpContextAccessor>();
        accessor.Setup(a => a.HttpContext).Returns(httpContext);

        var environment = new Mock<IHostEnvironment>();
        environment.Setup(e => e.EnvironmentName).Returns(env);

        return new UserContext(accessor.Object, environment.Object);
    }

    private static ClaimsPrincipal PrincipalCom(params Claim[] claims)
    {
        var identity = new ClaimsIdentity(claims, "Test");
        return new ClaimsPrincipal(identity);
    }

    // UserId
    [Fact]
    public void UserId_ComClaimNameIdentifier_RetornaId()
    {
        var principal = PrincipalCom(new Claim(ClaimTypes.NameIdentifier, "user-123"));
        var sut = CriarContexto(principal);

        sut.UserId.Should().Be("user-123");
    }

    [Fact]
    public void UserId_SemClaim_RetornaNull()
    {
        var sut = CriarContexto();

        sut.UserId.Should().BeNull();
    }

    // FamilyId
    [Fact]
    public void FamilyId_ComClaimFamilyId_RetornaFamilyId()
    {
        var principal = PrincipalCom(new Claim("FamilyId", "family-456"));
        var sut = CriarContexto(principal);

        sut.FamilyId.Should().Be("family-456");
    }

    [Fact]
    public void FamilyId_SemClaim_RetornaNull()
    {
        var sut = CriarContexto();

        sut.FamilyId.Should().BeNull();
    }

    // ActiveProfileId
    [Fact]
    public void ActiveProfileId_PrefereFamilyIdQuandoDisponivel()
    {
        var principal = PrincipalCom(
            new Claim(ClaimTypes.NameIdentifier, "user-123"),
            new Claim("FamilyId", "family-456"));
        var sut = CriarContexto(principal);

        sut.ActiveProfileId.Should().Be("family-456");
    }

    [Fact]
    public void ActiveProfileId_FallbackParaUserIdQuandoSemFamilyId()
    {
        var principal = PrincipalCom(new Claim(ClaimTypes.NameIdentifier, "user-123"));
        var sut = CriarContexto(principal);

        sut.ActiveProfileId.Should().Be("user-123");
    }

    // R19-SEC: o header X-Active-Profile-Id é escolhido pelo cliente — em produção só é
    // honrado se corresponder a um perfil do próprio usuário (UserId/FamilyId) ou se o
    // usuário for SystemAdmin. Antes, qualquer autenticado lia/escrevia dados de OUTRA
    // família enviando um id arbitrário (IDOR).
    [Fact]
    public void ActiveProfileId_HeaderArbitrarioEmProducao_EhIgnorado_FailClosed()
    {
        var principal = PrincipalCom(
            new Claim(ClaimTypes.NameIdentifier, "user-123"),
            new Claim("FamilyId", "family-456"));
        var sut = CriarContexto(principal, activeProfileIdHeader: "familia-da-vitima");

        sut.ActiveProfileId.Should().Be("family-456"); // cai no perfil real do usuário
    }

    [Fact]
    public void ActiveProfileId_HeaderComProprioUserId_EhHonrado()
    {
        var principal = PrincipalCom(
            new Claim(ClaimTypes.NameIdentifier, "user-123"),
            new Claim("FamilyId", "family-456"));
        var sut = CriarContexto(principal, activeProfileIdHeader: "user-123");

        sut.ActiveProfileId.Should().Be("user-123");
    }

    [Fact]
    public void ActiveProfileId_HeaderComPropriaFamilia_EhHonrado()
    {
        var principal = PrincipalCom(
            new Claim(ClaimTypes.NameIdentifier, "user-123"),
            new Claim("FamilyId", "family-456"));
        var sut = CriarContexto(principal, activeProfileIdHeader: "family-456");

        sut.ActiveProfileId.Should().Be("family-456");
    }

    [Fact]
    public void ActiveProfileId_HeaderArbitrario_SystemAdmin_EhHonrado()
    {
        var principal = PrincipalCom(
            new Claim(ClaimTypes.NameIdentifier, "admin-1"),
            new Claim(ClaimTypes.Role, HomeSync.Api.Models.Roles.SystemAdmin));
        var sut = CriarContexto(principal, activeProfileIdHeader: "qualquer-perfil");

        sut.ActiveProfileId.Should().Be("qualquer-perfil");
    }

    [Fact]
    public void ActiveProfileId_HeaderArbitrarioEmDevelopment_EhHonrado()
    {
        var principal = PrincipalCom(
            new Claim(ClaimTypes.NameIdentifier, "user-123"),
            new Claim("FamilyId", "family-456"));
        var sut = CriarContexto(principal, activeProfileIdHeader: "profile-custom", env: "Development");

        sut.ActiveProfileId.Should().Be("profile-custom");
    }

    [Fact]
    public void ActiveProfileId_SemContexto_RetornaStringVazia()
    {
        var sut = CriarContexto();

        sut.ActiveProfileId.Should().BeEmpty();
    }
}
