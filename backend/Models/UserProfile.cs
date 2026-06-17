namespace HomeSync.Api.Models;

/// <summary>
/// Perfil de usuário / grupo familiar.
/// </summary>
public class UserProfile : IDocument
{
    public string? Id { get; set; }

    public int Version { get; set; }


    public string Name { get; set; } = string.Empty;

    /// <summary>URL ou base64 do avatar.</summary>
    public string? AvatarUrl { get; set; }

    /// <summary>PIN de segurança para modo somente leitura (opcional).</summary>
    public string? ReadOnlyPin { get; set; }

    /// <summary>ID do dono deste perfil (FamilyId se em família, UserId caso contrário).</summary>
    public string? OwnerId { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
