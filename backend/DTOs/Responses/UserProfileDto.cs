namespace HomeSync.Api.DTOs.Responses;

public class UserProfileDto
{
    public string? Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? AvatarUrl { get; set; }
    public string? ReadOnlyPin { get; set; }
}
