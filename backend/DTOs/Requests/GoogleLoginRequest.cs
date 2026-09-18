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

    // Sem e-mail/nome aqui de propósito: tudo sai do token validado. Campo vindo do cliente é
    // campo que o cliente escolhe.
}

