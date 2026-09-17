using System.Security.Claims;
using FluentAssertions;
using HomeSync.Api.Architecture.Security;
using HomeSync.Api.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using Moq;

namespace HomeSync.Api.Tests.Services;

public class UserContextTests
{
    /// <summary>
    /// R22-S3: os atalhos de dev deixaram de depender de <c>IHostEnvironment</c> e passaram a ser
    /// flags explícitas (<see cref="DevAuthOptions"/>). O default aqui é TUDO desligado — o mesmo
    /// que a aplicação usa, inclusive em Development.
    /// </summary>
    private static UserContext CriarContexto(
        ClaimsPrincipal? principal = null,
        string? activeProfileIdHeader = null,
        DevAuthOptions? devAuth = null)
    {
        var httpContext = new DefaultHttpContext();

        if (principal != null)
            httpContext.User = principal;

        if (activeProfileIdHeader != null)
            httpContext.Request.Headers["X-Active-Profile-Id"] = activeProfileIdHeader;

        var accessor = new Mock<IHttpContextAccessor>();
        accessor.Setup(a => a.HttpContext).Returns(httpContext);

        return new UserContext(accessor.Object, Options.Create(devAuth ?? new DevAuthOptions()));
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
    public void ActiveProfileId_HeaderArbitrarioComFlagLigada_EhHonrado()
    {
        var principal = PrincipalCom(
            new Claim(ClaimTypes.NameIdentifier, "user-123"),
            new Claim("FamilyId", "family-456"));
        var sut = CriarContexto(
            principal,
            activeProfileIdHeader: "profile-custom",
            devAuth: new DevAuthOptions { AllowArbitraryActiveProfile = true });

        sut.ActiveProfileId.Should().Be("profile-custom");
    }

    /// <summary>
    /// R22-S3: o teste que garante a correção — estar em Development não basta mais. Sem a flag
    /// explícita, um X-Active-Profile-Id de outra família é ignorado e cai no perfil real.
    /// </summary>
    [Fact]
    public void ActiveProfileId_HeaderArbitrarioSemFlag_EhIgnorado()
    {
        var principal = PrincipalCom(
            new Claim(ClaimTypes.NameIdentifier, "user-123"),
            new Claim("FamilyId", "family-456"));
        var sut = CriarContexto(principal, activeProfileIdHeader: "familia-da-vitima");

        sut.ActiveProfileId.Should().Be("family-456");
    }

    [Fact]
    public void UserId_HeaderXUserIdSemFlag_EhIgnorado()
    {
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Headers["X-User-Id"] = "user-falsificado";
        var accessor = new Mock<IHttpContextAccessor>();
        accessor.Setup(a => a.HttpContext).Returns(httpContext);

        var sut = new UserContext(accessor.Object, Options.Create(new DevAuthOptions()));

        sut.UserId.Should().BeNull();
    }

    [Fact]
    public void UserId_HeaderXUserIdComFlagLigada_EhAceito()
    {
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Headers["X-User-Id"] = "user-de-teste";
        var accessor = new Mock<IHttpContextAccessor>();
        accessor.Setup(a => a.HttpContext).Returns(httpContext);

        var sut = new UserContext(
            accessor.Object,
            Options.Create(new DevAuthOptions { AllowHeaderIdentity = true }));

        sut.UserId.Should().Be("user-de-teste");
    }

    [Fact]
    public void ActiveProfileId_SemContexto_RetornaStringVazia()
    {
        var sut = CriarContexto();

        sut.ActiveProfileId.Should().BeEmpty();
    }
}
