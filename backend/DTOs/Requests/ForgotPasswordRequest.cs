namespace HomeSync.Api.DTOs.Requests;

/// <summary>
/// Solicitação de recuperação de senha por e-mail.
/// </summary>
public class ForgotPasswordRequest
{
    /// <summary>
    /// E-mail do usuário para envio das instruções de recuperação.
    /// </summary>
    public string Email { get; set; } = string.Empty;
}

