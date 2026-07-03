namespace HomeSync.Api.Models;

public class PasswordResetToken : IEntity
{
    public string? Id { get; set; }
    public uint Version { get; set; }
    public string UserId { get; set; } = string.Empty;
    /// <summary>SHA-256 hash do token raw enviado por e-mail.</summary>
    public string TokenHash { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
    public bool Used { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
