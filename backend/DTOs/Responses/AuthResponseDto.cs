namespace HomeSync.Api.DTOs.Responses;

/// <summary>
/// Resposta obtida após autenticação. Quando <c>RequiresTotp</c> for <c>true</c>, os campos
/// <c>User</c>, <c>Token</c> e <c>RefreshToken</c> ficam nulos — o cliente deve chamar
/// <c>POST /auth/verify-totp</c> com o <c>PendingToken</c> e o código TOTP.
/// </summary>
public class AuthResponseDto
{
    /// <summary>Informações resumidas do usuário autenticado (nulo durante pendência de TOTP).</summary>
    public UserDto? User { get; set; }

    /// <summary>Token JWT (expira em 1h). Nulo durante pendência de TOTP.</summary>
    public string? Token { get; set; }

    /// <summary>Refresh token de 30 dias. Nulo durante pendência de TOTP.</summary>
    public string? RefreshToken { get; set; }

    /// <summary>Verdadeiro quando o login está pendente de verificação TOTP (apenas SystemAdmin com 2FA).</summary>
    public bool RequiresTotp { get; set; }

    /// <summary>Token de sessão temporária para usar em <c>POST /auth/verify-totp</c> (válido por 5 minutos).</summary>
    public string? PendingToken { get; set; }
}

