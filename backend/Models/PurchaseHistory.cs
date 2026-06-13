using System;

namespace HomeSync.Api.Models;

public class PurchaseHistory : IDocument
{
    public string? Id { get; set; }
    public int Version { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? ProfileId { get; set; }
    public int TimesBought { get; set; } = 1;
    public DateTime LastBoughtAt { get; set; } = DateTime.UtcNow;
}
