namespace HomeSync.Api.DTOs.Requests;

/// <summary>
/// Confirmação da configuração de 2FA: fornece o código TOTP para validar que o app authenticator está sincronizado.
/// </summary>
public class ConfirmTwoFactorRequest
{
    /// <summary>Código TOTP gerado pelo authenticator para o segredo recém-criado.</summary>
    public string TotpCode { get; set; } = string.Empty;
}
