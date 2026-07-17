using System;
using System.Security.Cryptography;
using System.Text;

namespace HomeSync.Api.Helpers;

/// <summary>
/// Hash SHA-256 (hex) de tokens de sessão. Refresh tokens são guardados HASHEADOS no banco
/// (mesma abordagem do PasswordResetToken) — o valor bruto só vai ao cliente na emissão, nunca
/// é persistido. Assim um vazamento do banco (backup/read-replica/SQLi em outra tabela) não
/// expõe refresh tokens diretamente reutilizáveis.
/// </summary>
public static class TokenHasher
{
    public static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
