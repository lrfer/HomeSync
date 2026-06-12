using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace HomeSync.Api.Models;

public class Family : IDocument
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string? Id { get; set; }

    public int Version { get; set; }


    public string Name { get; set; } = string.Empty;
    public string FamilyCode { get; set; } = string.Empty;
    public string CreatorUserId { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
