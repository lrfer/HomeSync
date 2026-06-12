namespace HomeSync.Api.Models;

public interface IDocument
{
    string? Id { get; set; }
    int Version { get; set; }
}

