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
    /// Token JWT gerado para autorização de requisições subsequentes (expira em 1h).
    /// </summary>
    public string Token { get; set; } = string.Empty;

    /// <summary>
    /// Token opaco de longa duração para renovar o access token sem novo login (expira em 30 dias).
    /// </summary>
    public string? RefreshToken { get; set; }
}

