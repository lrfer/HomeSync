namespace HomeSync.Api.Models;

/// <summary>
/// Catálogo global de produtos com macros cadastrados por crowdsourcing.
/// </summary>
public class GlobalProduct : IEntity
{
    public string? Id { get; set; }

    public int Version { get; set; }

    public string Barcode { get; set; } = string.Empty;

    public string Brand { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public Macros MacrosPer100 { get; set; } = new();

    public string? CreatedByProfileId { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
