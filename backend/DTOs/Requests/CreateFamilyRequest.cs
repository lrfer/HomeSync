namespace HomeSync.Api.DTOs.Requests;

/// <summary>
/// Solicitação para criar uma nova família.
/// </summary>
public class CreateFamilyRequest
{
    /// <summary>
    /// O nome da família a ser criada.
    /// </summary>
    public string Name { get; set; } = string.Empty;
}
