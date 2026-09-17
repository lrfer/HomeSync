using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.DomainEvents;
using HomeSync.Api.Architecture.Events;
using HomeSync.Api.Features.Shopping.Services;
using HomeSync.Api.Services;

namespace HomeSync.Api.Features.Shopping;

/// <summary>
/// <paramref name="TagPath"/> vale para o lote inteiro (importação de receita/nota cai toda no
/// mesmo caminho). Itens que já tragam <c>TagId</c> próprio o mantêm.
/// </summary>
public record CreateShoppingItemsBatchCommand(List<ShoppingItem> Items, string? TagPath = null) : ICommand;

public class CreateShoppingItemsBatchCommandHandler : ICommandHandler<CreateShoppingItemsBatchCommand>
{
    private readonly IRepository<ShoppingItem> _shoppingItemRepository;
    private readonly IDomainEventDispatcher _domainEventDispatcher;
    private readonly IShoppingTagResolver _tagResolver;
    private readonly IUserContext _userContext;

    public CreateShoppingItemsBatchCommandHandler(
        IRepository<ShoppingItem> shoppingItemRepository,
        IDomainEventDispatcher domainEventDispatcher,
        IShoppingTagResolver tagResolver,
        IUserContext userContext)
    {
        _shoppingItemRepository = shoppingItemRepository;
        _domainEventDispatcher = domainEventDispatcher;
        _tagResolver = tagResolver;
        _userContext = userContext;
    }

    public async Task HandleAsync(CreateShoppingItemsBatchCommand command, CancellationToken cancellationToken = default)
    {
        var items = command.Items;
        if (items == null || items.Count == 0) return;
        var profileId = _userContext.GetRequiredActiveProfileId();
        // Resolvido UMA vez para o lote: dentro do laço, cada item criaria a mesma tag de novo
        // (leitura + escrita por item) e a segunda esbarraria no índice único.
        var batchTagId = await _tagResolver.ResolveForItemAsync(null, command.TagPath, cancellationToken);
        // TagId vindo do cliente passa pela MESMA checagem de dono da criação unitária (senão o
        // lote seria a porta dos fundos para escrever em tag de outro perfil); o cache evita
        // reler a mesma tag a cada item.
        var validatedTagIds = new Dictionary<string, string?>();
        foreach (var item in items)
        {
            item.ProfileId = profileId;
            item.CreatedByUserId = _userContext.UserId;
            item.CreatedAt = DateTime.UtcNow;
            // R20-B7: item novo nunca nasce "comprado" (ver CreateShoppingItemCommand).
            item.IsChecked = false;
            item.CheckedAt = null;

            var requestedTagId = item.TagId;
            if (string.IsNullOrEmpty(requestedTagId))
            {
                item.TagId = batchTagId;
                continue;
            }

            if (!validatedTagIds.TryGetValue(requestedTagId, out var validated))
            {
                validated = await _tagResolver.ResolveForItemAsync(requestedTagId, null, cancellationToken);
                validatedTagIds[requestedTagId] = validated;
            }
            item.TagId = validated;
        }
        await _shoppingItemRepository.CreateBatchAsync(items);

        var fId = _userContext.FamilyId ?? _userContext.UserId;
        var userId = _userContext.UserId;
        var userName = _userContext.UserName ?? _userContext.UserEmail ?? "Usuário";
        _domainEventDispatcher.Publish(new ShoppingItemsBatchImportedEvent(items.Count, fId, userId, userName));
    }
}
