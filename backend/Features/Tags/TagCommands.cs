using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Exceptions;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories.Interfaces;
using HomeSync.Api.Services;

namespace HomeSync.Api.Features.Tags;

// --- Commands ---

public record CreateTagCommand(string Name, string? ParentId, string Scope = TagScopes.Shopping) : ICommand<Tag>;

public record RenameTagCommand(string Id, string Name) : ICommand;

/// <summary>
/// Remove a tag. Os itens do ramo são realocados (D4): filhos de uma subtag sobem para a
/// principal; itens de uma principal caem na "Geral". Apagar a própria "Geral" é recusado.
/// </summary>
public record DeleteTagCommand(string Id) : ICommand;

// --- Handlers ---

public class CreateTagCommandHandler : ICommandHandler<CreateTagCommand, Tag>
{
    private readonly ITagService _tagService;
    private readonly IUserContext _userContext;

    public CreateTagCommandHandler(ITagService tagService, IUserContext userContext)
    {
        _tagService = tagService;
        _userContext = userContext;
    }

    public async Task<Tag> HandleAsync(CreateTagCommand command, CancellationToken cancellationToken = default)
    {
        var profileId = _userContext.ActiveProfileId;
        if (string.IsNullOrEmpty(profileId))
        {
            throw new BadRequestException("error.profileRequired");
        }

        var scope = TagScopes.IsValid(command.Scope) ? command.Scope : TagScopes.Shopping;

        if (string.IsNullOrEmpty(command.ParentId))
        {
            return await _tagService.ResolvePathAsync(command.Name, profileId, scope, cancellationToken);
        }

        await _tagService.EnsureValidParentAsync(command.ParentId, profileId, scope, cancellationToken);
        return await _tagService.GetOrCreateAsync(command.Name, command.ParentId, profileId, scope, cancellationToken);
    }
}

public class RenameTagCommandHandler : ICommandHandler<RenameTagCommand>
{
    private readonly IRepository<Tag> _tags;
    private readonly IUserContext _userContext;

    public RenameTagCommandHandler(IRepository<Tag> tags, IUserContext userContext)
    {
        _tags = tags;
        _userContext = userContext;
    }

    public async Task HandleAsync(RenameTagCommand command, CancellationToken cancellationToken = default)
    {
        var tag = await LoadOwnedAsync(_tags, _userContext, command.Id, cancellationToken);

        var clean = command.Name.Trim();
        if (clean.Length == 0)
        {
            throw new BadRequestException("error.tagNameRequired");
        }

        var siblings = await _tags.FindReadOnlyAsync(
            t => t.ProfileId == tag.ProfileId && t.Scope == tag.Scope && t.ParentId == tag.ParentId, cancellationToken);
        if (siblings.Any(s => s.Id != tag.Id && string.Equals(s.Name, clean, StringComparison.OrdinalIgnoreCase)))
        {
            throw new ConflictException("error.tagAlreadyExists");
        }

        tag.Name = clean;
        _tags.Update(tag.Id!, tag);
    }

    internal static async Task<Tag> LoadOwnedAsync(IRepository<Tag> tags, IUserContext userContext, string id, CancellationToken cancellationToken)
    {
        var tag = await tags.GetByIdAsync(id, cancellationToken);
        if (tag == null)
        {
            throw new NotFoundException("error.tagNotFound");
        }

        var profileId = userContext.ActiveProfileId;
        if (!string.IsNullOrEmpty(profileId) && tag.ProfileId != profileId)
        {
            throw new ForbiddenException("error.accessDeniedNotYourProfile");
        }

        return tag;
    }
}

public class DeleteTagCommandHandler : ICommandHandler<DeleteTagCommand>
{
    private readonly IRepository<Tag> _tags;
    private readonly IRepository<ShoppingItem> _shoppingItems;
    private readonly ITagService _tagService;
    private readonly IUserContext _userContext;

    public DeleteTagCommandHandler(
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

    public async Task HandleAsync(DeleteTagCommand command, CancellationToken cancellationToken = default)
    {
        var tag = await RenameTagCommandHandler.LoadOwnedAsync(_tags, _userContext, command.Id, cancellationToken);

        if (tag.ParentId == null && string.Equals(tag.Name, Tag.DefaultName, StringComparison.OrdinalIgnoreCase))
        {
            // "Geral" é o destino dos órfãos — apagá-la deixaria itens sem caminho (D4).
            throw new BadRequestException("error.cannotDeleteDefaultTag");
        }

        var affectedIds = await _tagService.ExpandScopeAsync(tag.Id!, cancellationToken);

        // Destino dos itens: a principal (se estamos apagando uma subtag) ou a "Geral".
        var fallback = tag.ParentId != null
            ? await _tags.GetByIdAsync(tag.ParentId, cancellationToken)
            : await _tagService.EnsureDefaultTagAsync(tag.ProfileId!, tag.Scope, cancellationToken);

        var orphans = await _shoppingItems.FindAsync(
            s => s.TagId != null && affectedIds.Contains(s.TagId), cancellationToken);
        foreach (var item in orphans)
        {
            item.TagId = fallback?.Id;
            _shoppingItems.Update(item.Id!, item);
        }

        // As subtags caem junto pelo cascade da FK.
        await _tags.DeleteAsync(tag.Id!, cancellationToken);
    }
}
