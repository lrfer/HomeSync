using FluentAssertions;
using HomeSync.Api.Helpers;

namespace HomeSync.Api.Tests.Services;

public class PasswordHasherTests
{
    [Fact]
    public void HashPassword_GeraHashNaoIgualAoTextoOriginal()
    {
        var senha = "Senha@Secreta123";
        var hash = PasswordHasher.HashPassword(senha);

        hash.Should().NotBe(senha);
    }

    [Fact]
    public void HashPassword_GeraHashDiferentePorChamada_DevidoAoSaltAleatorio()
    {
        var senha = "Senha@Secreta123";
        var hash1 = PasswordHasher.HashPassword(senha);
        var hash2 = PasswordHasher.HashPassword(senha);

        hash1.Should().NotBe(hash2);
    }

    [Fact]
    public void HashPassword_FormatoContemTresParts_SeparadosPorPonto()
    {
        var hash = PasswordHasher.HashPassword("TestPass@1");

        var parts = hash.Split('.');
        parts.Should().HaveCount(3);
    }

    [Fact]
    public void HashPassword_PrimeiraPartContem600000Iteracoes()
    {
        var hash = PasswordHasher.HashPassword("TestPass@1");
        var iteracoes = hash.Split('.')[0];

        iteracoes.Should().Be("600000");
    }

    [Fact]
    public void VerifyPassword_SenhaCorreta_RetornaTrue()
    {
        var senha = "Senha@Secreta123";
        var hash = PasswordHasher.HashPassword(senha);

        var result = PasswordHasher.VerifyPassword(senha, hash);

        result.Should().BeTrue();
    }

    [Fact]
    public void VerifyPassword_SenhaErrada_RetornaFalse()
    {
        var hash = PasswordHasher.HashPassword("Senha@Correta1");

        var result = PasswordHasher.VerifyPassword("Senha@Errada1", hash);

        result.Should().BeFalse();
    }

    [Theory]
    [InlineData("")]
    [InlineData("hash-invalido")]
    [InlineData("apenas.duas.partes.a.mais")]
    public void VerifyPassword_HashMalformado_RetornaFalse(string hashInvalido)
    {
        var result = PasswordHasher.VerifyPassword("qualquer-senha", hashInvalido);

        result.Should().BeFalse();
    }

    [Fact]
    public void VerifyPassword_SensivelaCase_RetornaFalse()
    {
        var hash = PasswordHasher.HashPassword("Senha@Secreta123");

        var result = PasswordHasher.VerifyPassword("senha@secreta123", hash);

        result.Should().BeFalse();
    }

    [Fact]
    public void VerifyPassword_Retrocompativel_AceitaHashCom10000Iteracoes()
    {
        // Simula um hash legado gerado com 10.000 iterações (formato válido mas parâmetro diferente)
        var senha = "Velha@Senha1";
        var salt = System.Security.Cryptography.RandomNumberGenerator.GetBytes(16);
        var hashBytes = System.Security.Cryptography.Rfc2898DeriveBytes.Pbkdf2(
            senha, salt, 10_000, System.Security.Cryptography.HashAlgorithmName.SHA256, 32);
        var hashLegado = $"10000.{Convert.ToBase64String(salt)}.{Convert.ToBase64String(hashBytes)}";

        var result = PasswordHasher.VerifyPassword(senha, hashLegado);

        result.Should().BeTrue();
    }
}
