using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Exceptions;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories.Interfaces;

namespace HomeSync.Api.Services;

/// <inheritdoc cref="ITagService"/>
public class TagService : ITagService, Architecture.CQRS.IScopedStateReset
{
    /// <summary>Separador do caminho digitado inline ("mercado/carne").</summary>
    public const char PathSeparator = '/';

    private readonly IRepository<Tag> _tags;

    /// <summary>
    /// Tags criadas neste escopo de requisição e ainda NÃO commitadas. O repositório consulta o
    /// banco, que não enxerga o que está apenas no ChangeTracker: sem isto, resolver
    /// "mercado" e depois "mercado/carne" na mesma transação criava DUAS principais "mercado" e
    /// o commit estourava no índice único.
    /// </summary>
    private readonly Dictionary<string, Tag> _pendingByKey = new();

    private readonly IUserContext _userContext;

    public TagService(IRepository<Tag> tags, IUserContext userContext)
    {
        _tags = tags;
        _userContext = userContext;
    }

    /// <summary>
    /// Tentativa desfeita: as tags "pendentes" dela não existem mais no banco nem no tracker.
    /// Mantê-las faria a nova tentativa apontar o item para uma tag inexistente.
    /// </summary>
    public void ResetScopedState() => _pendingByKey.Clear();

    private static string PendingKey(string profileId, string scope, string? parentId, string name) =>
        $"{profileId}|{scope}|{parentId ?? string.Empty}|{name.ToLowerInvariant()}";

    public async Task<Tag> EnsureDefaultTagAsync(string profileId, string scope = TagScopes.Shopping, CancellationToken cancellationToken = default)
    {
        return await GetOrCreateAsync(Tag.DefaultName, null, profileId, scope, cancellationToken);
    }

    public async Task<Tag> ResolvePathAsync(string? path, string profileId, string scope = TagScopes.Shopping, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(profileId))
        {
            throw new BadRequestException("error.profileRequired");
        }

        var segments = (path ?? string.Empty)
            .Split(PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList();

        if (segments.Count == 0)
        {
            return await EnsureDefaultTagAsync(profileId, scope, cancellationToken);
        }

        if (segments.Count > 2)
        {
            throw new BadRequestException("error.tagMaxTwoLevels");
        }

        var root = await GetOrCreateAsync(segments[0], null, profileId, scope, cancellationToken);
        if (segments.Count == 1) return root;

        return await GetOrCreateAsync(segments[1], root.Id, profileId, scope, cancellationToken);
    }

    public async Task<List<string>> ExpandScopeAsync(string tagId, CancellationToken cancellationToken = default)
    {
        var ids = new List<string> { tagId };
        // Só descemos UM nível porque a árvore tem no máximo 2 (D2) — nada de recursão.
        var children = await _tags.FindReadOnlyAsync(t => t.ParentId == tagId, cancellationToken);
        ids.AddRange(children.Where(c => c.Id != null).Select(c => c.Id!));
        return ids;
    }

    public async Task EnsureValidParentAsync(string parentId, string profileId, string scope, CancellationToken cancellationToken = default)
    {
        var parent = await _tags.GetByIdReadOnlyAsync(parentId, cancellationToken);
        if (parent == null)
        {
            throw new NotFoundException("error.tagNotFound");
        }

        if (parent.ProfileId != profileId || parent.Scope != scope)
        {
            throw new ForbiddenException("error.accessDeniedNotYourProfile");
        }

        // O pai precisa ser uma PRINCIPAL: aceitar uma subtag como pai criaria o 3º nível.
        if (parent.ParentId != null)
        {
            throw new BadRequestException("error.tagMaxTwoLevels");
        }
    }

    /// <summary>
    /// Lê-ou-cria mantendo a unicidade case-insensitive (D5). A leitura usa comparação
    /// case-insensitive em memória porque o filtro precisa valer também no provider InMemory dos
    /// testes, onde não existe <c>citext</c>; no Postgres o índice único é a garantia final.
    /// </summary>
    public async Task<Tag> GetOrCreateAsync(string name, string? parentId, string profileId, string scope = TagScopes.Shopping, CancellationToken cancellationToken = default)
    {
        var clean = name.Trim();
        if (clean.Length == 0)
        {
            throw new BadRequestException("error.tagNameRequired");
        }

        var key = PendingKey(profileId, scope, parentId, clean);
        if (_pendingByKey.TryGetValue(key, out var pending)) return pending;

        var siblings = await _tags.FindAsync(
            t => t.ProfileId == profileId && t.Scope == scope && t.ParentId == parentId,
            cancellationToken);

        var existing = siblings.FirstOrDefault(t => string.Equals(t.Name, clean, StringComparison.OrdinalIgnoreCase));
        if (existing != null) return existing;

        var tag = new Tag
        {
            Id = Guid.NewGuid().ToString(),
            Name = clean,
            ParentId = parentId,
            ProfileId = profileId,
            CreatedByUserId = _userContext.UserId,
            Scope = scope,
            UsageFrequency = 0,
            CreatedAt = DateTime.UtcNow,
        };

        await _tags.CreateAsync(tag, cancellationToken);
        _pendingByKey[key] = tag;
        return tag;
    }
}
