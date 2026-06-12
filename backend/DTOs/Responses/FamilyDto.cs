namespace HomeSync.Api.DTOs.Responses;

public class FamilyDto
{
    public string? Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string FamilyCode { get; set; } = string.Empty;
    public string CreatorUserId { get; set; } = string.Empty;
}
