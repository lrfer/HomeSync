namespace HomeSync.Api.DTOs.Requests;

public class GoogleLoginRequest
{
    public string IdToken { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? Name { get; set; }
}
