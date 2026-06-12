namespace HomeSync.Api.DTOs.Requests;

/// <summary>
/// Dados de requisição de login simplificado ou auto-registro/entrada rápida.
/// </summary>
public class LoginBasicRequest
{
    /// <summary>
    /// E-mail do usuário.
    /// </summary>
    public string Email { get; set; } = string.Empty;

    /// <summary>
    /// Nome do usuário (opcional).
    /// </summary>
    public string? Name { get; set; }

    /// <summary>
    /// Senha do usuário (opcional).
    /// </summary>
    public string? Password { get; set; }

    /// <summary>
    /// Código de família a se associar (opcional).
    /// </summary>
    public string? FamilyCode { get; set; }
}

