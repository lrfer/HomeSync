namespace HomeSync.Api.DTOs.Requests;

/// <summary>
/// Redefinição de senha com token recebido por e-mail.
/// </summary>
public class ResetPasswordRequest
{
    /// <summary>Token recebido no link de redefinição.</summary>
    public string Token { get; set; } = string.Empty;

    /// <summary>Nova senha do usuário.</summary>
    public string NewPassword { get; set; } = string.Empty;
}
