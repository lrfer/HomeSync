namespace HomeSync.Api.DTOs.Requests;

/// <summary>
/// DTO contendo dados para relatar um bug e opcionalmente associar um log de erro.
/// </summary>
public class ReportBugRequestDto
{
    /// <summary>
    /// Título descritivo do bug.
    /// </summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>
    /// Descrição detalhada do bug.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// ID opcional do log de erro associado ao relatório.
    /// </summary>
    public string? LogId { get; set; }
}
