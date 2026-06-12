using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace HomeSync.Api.Models;

/// <summary>
/// Perfil de usuário / grupo familiar.
/// </summary>
public class UserProfile : IDocument
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string? Id { get; set; }

    public int Version { get; set; }


    public string Name { get; set; } = string.Empty;

    /// <summary>URL ou base64 do avatar.</summary>
    public string? AvatarUrl { get; set; }

    /// <summary>PIN de segurança para modo somente leitura (opcional).</summary>
    public string? ReadOnlyPin { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
