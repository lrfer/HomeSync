namespace HomeSync.Api.DTOs.Responses;

/// <summary>
/// Resposta obtida após autenticação bem-sucedida.
/// </summary>
public class AuthResponseDto
{
    /// <summary>
    /// Informações resumidas do usuário autenticado.
    /// </summary>
    public UserDto User { get; set; } = null!;

    /// <summary>
    /// Token JWT gerado para autorização de requisições subsequentes.
    /// </summary>
    public string Token { get; set; } = string.Empty;
}

