namespace HomeSync.Api.DTOs.Requests;

public class LoginBasicRequest
{
    public string Email { get; set; } = string.Empty;
    public string? Name { get; set; }
    public string? Password { get; set; }
    public string? FamilyCode { get; set; }
}
