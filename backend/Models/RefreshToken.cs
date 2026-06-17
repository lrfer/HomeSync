namespace HomeSync.Api.Models;

public class RefreshToken : IDocument
{
    public string? Id { get; set; }
    public int Version { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string Token { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
    public bool IsRevoked { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
