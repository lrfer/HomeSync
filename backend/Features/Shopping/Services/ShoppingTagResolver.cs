using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Exceptions;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories.Interfaces;
using HomeSync.Api.Services;

namespace HomeSync.Api.Features.Shopping.Services;

/// <summary>
/// Decide o <c>TagId</c> de um item de compras a partir do que o cliente mandou. Compartilhado
/// por criação, atualização e replay offline para que a regra de D3/D4 exista num lugar só.
/// </summary>
public interface IShoppingTagResolver
{
    /// <summary>
    /// Ordem de precedência: <paramref name="tagId"/> válido do perfil → <paramref name="tagPath"/>
    /// resolvido (criando níveis) → "Geral". Um <paramref name="tagId"/> de OUTRO perfil é
    /// recusado, não silenciosamente trocado.
    /// </summary>
    Task<string?> ResolveForItemAsync(string? tagId, string? tagPath, CancellationToken cancellationToken = default);
}

public class ShoppingTagResolver : IShoppingTagResolver
{
    private readonly IRepository<Tag> _tags;
    private readonly ITagService _tagService;
    private readonly IUserContext _userContext;

    public ShoppingTagResolver(IRepository<Tag> tags, ITagService tagService, IUserContext userContext)
    {
        _tags = tags;
        _tagService = tagService;
        _userContext = userContext;
    }

    public async Task<string?> ResolveForItemAsync(string? tagId, string? tagPath, CancellationToken cancellationToken = default)
    {
        var profileId = _userContext.GetRequiredActiveProfileId();
        if (string.IsNullOrEmpty(profileId)) return null;

        if (!string.IsNullOrEmpty(tagId))
        {
            var tag = await _tags.GetByIdReadOnlyAsync(tagId, cancellationToken);
            if (tag == null)
            {
                throw new NotFoundException("error.tagNotFound");
            }
            if (tag.ProfileId != profileId || tag.Scope != TagScopes.Shopping)
            {
                throw new ForbiddenException("error.accessDeniedNotYourProfile");
            }
            return tag.Id;
        }

        var resolved = await _tagService.ResolvePathAsync(tagPath, profileId, TagScopes.Shopping, cancellationToken);
        return resolved.Id;
    }
}
