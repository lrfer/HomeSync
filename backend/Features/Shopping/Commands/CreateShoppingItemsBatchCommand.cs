using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.DomainEvents;
using HomeSync.Api.Architecture.Events;
using HomeSync.Api.Services;

namespace HomeSync.Api.Features.Shopping;

public record CreateShoppingItemsBatchCommand(List<ShoppingItem> Items) : ICommand;

public class CreateShoppingItemsBatchCommandHandler : ICommandHandler<CreateShoppingItemsBatchCommand>
{
    private readonly IRepository<ShoppingItem> _shoppingItemRepository;
    private readonly IDomainEventDispatcher _domainEventDispatcher;
    private readonly IUserContext _userContext;

    public CreateShoppingItemsBatchCommandHandler(
        IRepository<ShoppingItem> shoppingItemRepository,
        IDomainEventDispatcher domainEventDispatcher,
        IUserContext userContext)
    {
        _shoppingItemRepository = shoppingItemRepository;
        _domainEventDispatcher = domainEventDispatcher;
        _userContext = userContext;
    }

    public async Task HandleAsync(CreateShoppingItemsBatchCommand command, CancellationToken cancellationToken = default)
    {
        var items = command.Items;
        if (items == null || items.Count == 0) return;
        var profileId = _userContext.ActiveProfileId;
        foreach (var item in items)
        {
            item.ProfileId = profileId;
            item.CreatedAt = DateTime.UtcNow;
            // R20-B7: item novo nunca nasce "comprado" (ver CreateShoppingItemCommand).
            item.IsChecked = false;
            item.CheckedAt = null;
        }
        await _shoppingItemRepository.CreateBatchAsync(items);

        var fId = _userContext.FamilyId ?? _userContext.UserId;
        var userId = _userContext.UserId;
        var userName = _userContext.UserName ?? _userContext.UserEmail ?? "Usuário";
        _domainEventDispatcher.Publish(new ShoppingItemsBatchImportedEvent(items.Count, fId, userId, userName));
    }
}
