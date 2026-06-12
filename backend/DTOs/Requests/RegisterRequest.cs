namespace HomeSync.Api.DTOs.Requests;

/// <summary>
/// Solicitação de registro de uma nova conta de usuário.
/// </summary>
public class RegisterRequest
{
    /// <summary>
    /// E-mail a ser associado à nova conta.
    /// </summary>
    public string Email { get; set; } = string.Empty;

    /// <summary>
    /// Senha para a conta a ser criada.
    /// </summary>
    public string Password { get; set; } = string.Empty;

    /// <summary>
    /// Nome completo ou de exibição do usuário (opcional).
    /// </summary>
    public string? Name { get; set; }

    /// <summary>
    /// Código opcional de família para já associar o usuário à família no registro.
    /// </summary>
    public string? FamilyCode { get; set; }
}

