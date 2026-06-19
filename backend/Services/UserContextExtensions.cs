namespace HomeSync.Api.Services;

public static class UserContextExtensions
{
    /// <summary>
    /// Retorna o UserId do contexto atual ou lança <see cref="Exceptions.BadRequestException"/>
    /// quando ausente. Centraliza a checagem antes compartilhada por handlers de controller.
    /// </summary>
    public static string GetRequiredUserId(
        this IUserContext userContext,
        string errorMessage = "Identificação do usuário é necessária.")
    {
        var userId = userContext.UserId;
        if (string.IsNullOrEmpty(userId))
            throw new Exceptions.BadRequestException(errorMessage);
        return userId;
    }
}
