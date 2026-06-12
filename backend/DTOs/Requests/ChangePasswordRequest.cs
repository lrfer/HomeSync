namespace HomeSync.Api.DTOs.Requests;

/// <summary>
/// Solicitação para alteração de senha de usuário.
/// </summary>
public class ChangePasswordRequest
{
    /// <summary>
    /// A senha atual do usuário.
    /// </summary>
    public string CurrentPassword { get; set; } = string.Empty;

    /// <summary>
    /// A nova senha a ser definida.
    /// </summary>
    public string NewPassword { get; set; } = string.Empty;
}

