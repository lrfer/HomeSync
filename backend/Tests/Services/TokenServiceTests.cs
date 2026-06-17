using FluentAssertions;
using HomeSync.Api.Models;
using HomeSync.Api.Services;
using Microsoft.Extensions.Configuration;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace HomeSync.Api.Tests.Services;

public class TokenServiceTests
{
    private static TokenService CriarSut(string? secret = null)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Secret"] = secret ?? "chave-de-teste-super-secreta-com-256-bits-ok!"
            })
            .Build();
        return new TokenService(config);
    }

    private static User CriarUsuario(string id = "user-1", string email = "test@test.com",
        string role = Roles.Member, string? familyId = null, List<string>? allowedTabs = null) =>
        new()
        {
            Id = id,
            Name = "Usuário Teste",
            Email = email,
            Role = role,
            FamilyId = familyId,
            AllowedTabs = allowedTabs ?? new List<string>()
        };

    [Fact]
    public void GenerateToken_RetornaStringNaoVazia()
    {
        var sut = CriarSut();
        var user = CriarUsuario();

        var token = sut.GenerateToken(user);

        token.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public void GenerateToken_TokenContemClaimsDoUsuario()
    {
        var sut = CriarSut();
        var user = CriarUsuario(id: "user-99", email: "luiz@test.com", role: Roles.FamilyAdmin);

        var tokenStr = sut.GenerateToken(user);

        var handler = new JwtSecurityTokenHandler();
        var token = handler.ReadJwtToken(tokenStr);

        // ReadJwtToken preserva os nomes curtos do JWT (nameid, email, role)
        // não os URIs longos do .NET (ClaimTypes.NameIdentifier, etc.)
        token.Claims.Should().Contain(c => c.Value == "user-99");
        token.Claims.Should().Contain(c => c.Value == "luiz@test.com");
        token.Claims.Should().Contain(c => c.Value == Roles.FamilyAdmin);
    }

    [Fact]
    public void GenerateToken_TokenContemIssuerEAudience_Corretos()
    {
        var sut = CriarSut();
        var tokenStr = sut.GenerateToken(CriarUsuario());

        var handler = new JwtSecurityTokenHandler();
        var token = handler.ReadJwtToken(tokenStr);

        token.Issuer.Should().Be("homesync-api");
        token.Audiences.Should().Contain("homesync-app");
    }

    [Fact]
    public void GenerateToken_TokenExpiraEm1Hora()
    {
        var sut = CriarSut();
        var antes = DateTime.UtcNow;
        var tokenStr = sut.GenerateToken(CriarUsuario());

        var handler = new JwtSecurityTokenHandler();
        var token = handler.ReadJwtToken(tokenStr);

        token.ValidTo.Should().BeCloseTo(antes.AddHours(1), TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void GenerateToken_TokenContemFamilyId_QuandoDefinido()
    {
        var sut = CriarSut();
        var user = CriarUsuario(familyId: "fam-123");

        var tokenStr = sut.GenerateToken(user);
        var handler = new JwtSecurityTokenHandler();
        var token = handler.ReadJwtToken(tokenStr);

        token.Claims.First(c => c.Type == "FamilyId").Value.Should().Be("fam-123");
    }

    [Fact]
    public void GenerateToken_TokenContemAllowedTabs_SeparadosPorVirgula()
    {
        var sut = CriarSut();
        var user = CriarUsuario(allowedTabs: new List<string> { "recipes", "pantry" });

        var tokenStr = sut.GenerateToken(user);
        var handler = new JwtSecurityTokenHandler();
        var token = handler.ReadJwtToken(tokenStr);

        token.Claims.First(c => c.Type == "AllowedTabs").Value.Should().Contain("recipes");
    }

    [Fact]
    public void GenerateToken_SemJwtSecret_LancaInvalidOperationException()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Jwt:Secret"] = null })
            .Build();
        var sut = new TokenService(config);

        var act = () => sut.GenerateToken(CriarUsuario());

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*Jwt:Secret*");
    }

    [Fact]
    public void GenerateRefreshToken_RetornaStringBase64NaoVazia()
    {
        var sut = CriarSut();

        var token = sut.GenerateRefreshToken();

        token.Should().NotBeNullOrEmpty();
        var bytes = Convert.FromBase64String(token);
        bytes.Should().HaveCount(64);
    }

    [Fact]
    public void GenerateRefreshToken_GeraValoresDiferentes_PorChamada()
    {
        var sut = CriarSut();

        var t1 = sut.GenerateRefreshToken();
        var t2 = sut.GenerateRefreshToken();

        t1.Should().NotBe(t2);
    }
}
