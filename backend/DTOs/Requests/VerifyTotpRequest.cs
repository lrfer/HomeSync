namespace HomeSync.Api.DTOs.Requests;

/// <summary>
/// Segunda etapa do login para SystemAdmin com 2FA: fornece o token de sessão pendente e o código TOTP.
/// </summary>
public class VerifyTotpRequest
{
    /// <summary>Token recebido em <c>AuthResponseDto.PendingToken</c> (válido por 5 minutos).</summary>
    public string PendingToken { get; set; } = string.Empty;

    /// <summary>Código TOTP de 6 dígitos gerado pelo authenticator.</summary>
    public string TotpCode { get; set; } = string.Empty;
}
