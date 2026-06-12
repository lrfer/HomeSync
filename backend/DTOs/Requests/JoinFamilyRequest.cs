namespace HomeSync.Api.DTOs.Requests;

/// <summary>
/// Solicitação para associar um usuário a uma família existente via código.
/// </summary>
public class JoinFamilyRequest
{
    /// <summary>
    /// O código de convite da família.
    /// </summary>
    public string FamilyCode { get; set; } = string.Empty;

    /// <summary>
    /// ID do usuário que deseja entrar na família.
    /// </summary>
    public string UserId { get; set; } = string.Empty;
}

