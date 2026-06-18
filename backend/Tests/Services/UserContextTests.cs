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

    [Fact]
    public void ActiveProfileId_HeaderXActiveProfileIdSobrepoeClaims()
    {
        var principal = PrincipalCom(
            new Claim(ClaimTypes.NameIdentifier, "user-123"),
            new Claim("FamilyId", "family-456"));
        var sut = CriarContexto(principal, activeProfileIdHeader: "profile-custom");

        sut.ActiveProfileId.Should().Be("profile-custom");
    }

    [Fact]
    public void ActiveProfileId_SemContexto_RetornaStringVazia()
    {
        var sut = CriarContexto();

        sut.ActiveProfileId.Should().BeEmpty();
    }
}
