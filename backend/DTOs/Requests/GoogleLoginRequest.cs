namespace HomeSync.Api.DTOs.Requests;

/// <summary>
/// Solicitação para autenticação utilizando o Google Sign-In.
/// </summary>
public class GoogleLoginRequest
{
    /// <summary>
    /// Token ID do Google recebido após login bem-sucedido no cliente.
    /// </summary>
    public string IdToken { get; set; } = string.Empty;

    /// <summary>
    /// E-mail do usuário (opcional, extraído/verificado pelo servidor via token).
    /// </summary>
    public string? Email { get; set; }

    /// <summary>
    /// Nome do usuário (opcional, extraído do perfil do Google).
    /// </summary>
    public string? Name { get; set; }
}

