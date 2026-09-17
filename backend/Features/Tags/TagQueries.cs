using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.DTOs.Responses;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories.Interfaces;
using HomeSync.Api.Services;

namespace HomeSync.Api.Features.Tags;

/// <summary>
/// Árvore de tags do perfil no escopo pedido, já com o contador de itens ativos por tag.
/// Garante a existência da "Geral" (D4) — perfil novo nunca devolve lista vazia.
/// </summary>
public record GetTagTreeQuery(string Scope = TagScopes.Shopping) : IQuery<List<TagDto>>;

public class GetTagTreeQueryHandler : IQueryHandler<GetTagTreeQuery, List<TagDto>>
{
    private readonly IRepository<Tag> _tags;
    private readonly IRepository<ShoppingItem> _shoppingItems;
    private readonly ITagService _tagService;
    private readonly IUserContext _userContext;

    public GetTagTreeQueryHandler(
        IRepository<Tag> tags,
        IRepository<ShoppingItem> shoppingItems,
        ITagService tagService,
        IUserContext userContext)
    {
        _tags = tags;
        _shoppingItems = shoppingItems;
        _tagService = tagService;
        _userContext = userContext;
    }

    public async Task<List<TagDto>> HandleAsync(GetTagTreeQuery query, CancellationToken cancellationToken = default)
    {
        var profileId = _userContext.GetRequiredActiveProfileId();
        if (string.IsNullOrEmpty(profileId)) return new List<TagDto>();

        var scope = TagScopes.IsValid(query.Scope) ? query.Scope : TagScopes.Shopping;

        await _tagService.EnsureDefaultTagAsync(profileId, scope, cancellationToken);

        var all = await _tags.FindAsync(t => t.ProfileId == profileId && t.Scope == scope, cancellationToken);

        // Contagem de itens ativos por TagId — só faz sentido no escopo de compras.
        var countByTagId = new Dictionary<string, int>();
        if (scope == TagScopes.Shopping)
        {
            var activeItems = await _shoppingItems.FindReadOnlyAsync(
                s => s.ProfileId == profileId && !s.IsChecked && s.TagId != null, cancellationToken);
            foreach (var item in activeItems)
            {
                countByTagId[item.TagId!] = countByTagId.GetValueOrDefault(item.TagId!) + 1;
            }
        }

        var childrenByParent = all
            .Where(t => t.ParentId != null)
            .GroupBy(t => t.ParentId!)
            .ToDictionary(g => g.Key, g => g.ToList());

        List<TagDto> roots = new();
        foreach (var root in all.Where(t => t.ParentId == null).OrderBy(t => t.Name))
        {
            var dto = ToDto(root, countByTagId);
            if (root.Id != null && childrenByParent.TryGetValue(root.Id, out var children))
            {
                dto.Children = children.OrderBy(c => c.Name).Select(c => ToDto(c, countByTagId)).ToList();
                // A principal mostra o total do seu ramo: os itens dela + os das subtags.
                dto.ItemCount += dto.Children.Sum(c => c.ItemCount);
            }
            roots.Add(dto);
        }

        // "Geral" sempre primeiro — é o destino padrão de quem nunca configurou tags.
        return roots
            .OrderByDescending(t => t.Name == Tag.DefaultName)
            .ThenBy(t => t.Name)
            .ToList();
    }

    private static TagDto ToDto(Tag tag, IReadOnlyDictionary<string, int> countByTagId) => new()
    {
        Id = tag.Id,
        Name = tag.Name,
        ParentId = tag.ParentId,
        Scope = tag.Scope,
        UsageFrequency = tag.UsageFrequency,
        ItemCount = tag.Id != null ? countByTagId.GetValueOrDefault(tag.Id) : 0,
    };
}
