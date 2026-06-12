namespace HomeSync.Api.DTOs.Responses;

/// <summary>
/// DTO representando um grupo familiar.
/// </summary>
public class FamilyDto
{
    /// <summary>
    /// ID único do grupo familiar.
    /// </summary>
    public string? Id { get; set; }

    /// <summary>
    /// Nome da família.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Código exclusivo de convite/associação à família.
    /// </summary>
    public string FamilyCode { get; set; } = string.Empty;

    /// <summary>
    /// ID do usuário que criou o grupo familiar.
    /// </summary>
    public string CreatorUserId { get; set; } = string.Empty;
}

