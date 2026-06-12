using System.Collections.Generic;

namespace HomeSync.Api.DTOs.Responses;

public class UserDto
{
    public string? Id { get; set; }
    public string Email { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? PictureUrl { get; set; }
    public string? FamilyId { get; set; }
    public string Role { get; set; } = "Member";
    public List<string> AllowedTabs { get; set; } = new();
}
