using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace HomeSync.Api.Models;

public class SystemLog : IDocument
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string? Id { get; set; }

    public string Level { get; set; } = "Error"; // "Info" | "Warning" | "Error" | "Fatal"
    public string Source { get; set; } = "Backend"; // "Backend" | "Frontend-Web" | "Frontend-Mobile"
    public string Message { get; set; } = string.Empty;
    public string? StackTrace { get; set; }
    public string? RequestPath { get; set; }
    public string? RequestMethod { get; set; }
    public string? UserId { get; set; }
    public string? UserEmail { get; set; }
    public string? UserAgent { get; set; }
    public string? DeviceDetails { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
