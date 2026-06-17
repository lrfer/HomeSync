namespace HomeSync.Api.Models;

public interface IEntity
{
    string? Id { get; set; }
    int Version { get; set; }
}
