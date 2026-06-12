namespace HomeSync.Api.DTOs.Requests;

/// <summary>
/// Solicitação de login tradicional com e-mail e senha.
/// </summary>
public class LoginRequest
{
    /// <summary>
    /// E-mail cadastrado do usuário.
    /// </summary>
    public string Email { get; set; } = string.Empty;

    /// <summary>
    /// Senha do usuário correspondente ao e-mail.
    /// </summary>
    public string Password { get; set; } = string.Empty;
}

