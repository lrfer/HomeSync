namespace HomeSync.Api.DTOs.Responses;

/// <summary>
/// Dados retornados ao iniciar a configuração de 2FA. Exibir o QR code ou o segredo manual para o usuário.
/// </summary>
public class TwoFactorSetupDto
{
    /// <summary>Segredo TOTP em Base32 — exibir como texto alternativo ao QR code.</summary>
    public string Secret { get; set; } = string.Empty;

    /// <summary>URI otpauth:// para gerar o QR code (compatível com Google Authenticator / Authy).</summary>
    public string QrUri { get; set; } = string.Empty;
}
