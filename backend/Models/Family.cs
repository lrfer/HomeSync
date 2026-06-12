namespace HomeSync.Api.Models;

public class Family : IDocument
{
    public string? Id { get; set; }

    public int Version { get; set; }


    public string Name { get; set; } = string.Empty;
    public string FamilyCode { get; set; } = string.Empty;
    public string CreatorUserId { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
