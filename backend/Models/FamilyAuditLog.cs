using System;

namespace HomeSync.Api.Models;

public class FamilyAuditLog : IDocument
{
    public string? Id { get; set; }

    public int Version { get; set; }


    public string FamilyId { get; set; } = string.Empty;
    public string UserId { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
