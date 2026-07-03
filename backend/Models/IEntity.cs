namespace HomeSync.Api.Models;

public interface IEntity
{
    string? Id { get; set; }
    uint Version { get; set; }
}
