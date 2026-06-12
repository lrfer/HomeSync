using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;
using System;

namespace HomeSync.Api.Models;

public class FamilyAuditLog : IDocument
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string? Id { get; set; }

    public int Version { get; set; }


    public string FamilyId { get; set; } = string.Empty;
    public string UserId { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
