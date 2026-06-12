namespace HomeSync.Api.DTOs.Requests;

public class CreateClientLogDto
{
    public string Level { get; set; } = "Error";
    public string? Source { get; set; }
    public string Message { get; set; } = string.Empty;
    public string? StackTrace { get; set; }
    public string? RequestPath { get; set; }
    public string? RequestMethod { get; set; }
    public string? UserEmail { get; set; }
    public string? DeviceDetails { get; set; }
}
