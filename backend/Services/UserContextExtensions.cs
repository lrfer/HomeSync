namespace HomeSync.Api.Services;

public static class UserContextExtensions
{
    /// <summary>
    /// Retorna o UserId do contexto atual ou lança <see cref="Exceptions.BadRequestException"/>
    /// quando ausente. Centraliza a checagem antes compartilhada por handlers de controller.
    /// </summary>
    public static string GetRequiredUserId(
        this IUserContext userContext,
        string errorMessage = "error.userIdRequired")
    {
        var userId = userContext.UserId;
        if (string.IsNullOrEmpty(userId))
            throw new Exceptions.BadRequestException(errorMessage);
        return userId;
    }

    /// <summary>
    /// Perfil ativo do chamador, FAIL-CLOSED.
    ///
    /// R22-S16: as queries usavam <c>string.IsNullOrEmpty(profileId) || x.ProfileId == profileId</c>.
    /// Esse predicado é traduzido para SQL pelo EF: com <c>profileId</c> vazio o primeiro termo é
    /// constante-verdadeiro e o WHERE de tenancy É ELIMINADO — a query passa a devolver as linhas
    /// de TODAS as famílias. Era inofensivo só porque <c>ActiveProfileId</c> nunca vem vazio numa
    /// request autenticada, mas essa garantia dependia de uma cadeia de invariantes espalhada por
    /// três arquivos e não sustentada por teste nenhum (o <c>TokenService</c>, por exemplo,
    /// contempla explicitamente <c>user.Id</c> nulo e emite o claim como string vazia).
    ///
    /// Um escopo ausente é uma falha, não um curinga: aqui vira 403 em vez de vazamento global.
    /// </summary>
    public static string GetRequiredActiveProfileId(this IUserContext userContext)
    {
        var profileId = userContext.ActiveProfileId;
        if (string.IsNullOrEmpty(profileId))
            throw new Exceptions.ForbiddenException("error.activeProfileNotIdentified");
        return profileId;
    }
}
