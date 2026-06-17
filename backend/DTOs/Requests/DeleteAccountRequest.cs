namespace HomeSync.Api.DTOs.Requests;

/// <summary>
/// Solicitação para exclusão permanente da conta do usuário.
/// A senha de confirmação é exigida para prevenir exclusões acidentais ou não autorizadas.
/// </summary>
public class DeleteAccountRequest
{
    /// <summary>
    /// Senha atual do usuário, usada como confirmação de identidade antes da exclusão.
    /// </summary>
    public string Password { get; set; } = string.Empty;
}
