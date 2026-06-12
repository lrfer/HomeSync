namespace HomeSync.Api.DTOs.Requests;

public class CreateFamilyRequest
{
    public string Name { get; set; } = string.Empty;
    public string CreatorUserId { get; set; } = string.Empty;
}
