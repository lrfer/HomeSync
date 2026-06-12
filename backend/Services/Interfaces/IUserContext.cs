namespace HomeSync.Api.Services;

public interface IUserContext
{
    string? UserId { get; }
    string? FamilyId { get; }
    string? UserName { get; }
    string? UserEmail { get; }
    string? Role { get; }
    string ActiveProfileId { get; }
}
