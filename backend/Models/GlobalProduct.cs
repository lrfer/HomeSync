using System.ComponentModel.DataAnnotations;

namespace HomeSync.Api.Models;

/// <summary>
/// Catálogo global de produtos com macros cadastrados por crowdsourcing.
/// </summary>
public class GlobalProduct : IEntity
{
    public string? Id { get; set; }

    public uint Version { get; set; }

    [MaxLength(50)]
    public string Barcode { get; set; } = string.Empty;

    [MaxLength(200)]
    public string Brand { get; set; } = string.Empty;

    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    public Macros MacrosPer100 { get; set; } = new();

    public string? CreatedByProfileId { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
