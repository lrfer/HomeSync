using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.DomainEvents;
using HomeSync.Api.Architecture.Events;
using HomeSync.Api.Services;

namespace HomeSync.Api.Features.Shopping;

public record FinishShoppingListCommand(string ListName, IReadOnlyList<string> CheckedIds) : ICommand;

public class FinishShoppingListCommandHandler : ICommandHandler<FinishShoppingListCommand>
{
    private readonly IRepository<ShoppingItem> _shoppingItemRepository;
    private readonly IRepository<PantryItem> _pantryRepository;
    private readonly IDomainEventDispatcher _domainEventDispatcher;
    private readonly IUserContext _userContext;

    public FinishShoppingListCommandHandler(
        IRepository<ShoppingItem> shoppingItemRepository,
        IRepository<PantryItem> pantryRepository,
        IDomainEventDispatcher domainEventDispatcher,
        IUserContext userContext)
    {
        _shoppingItemRepository = shoppingItemRepository;
        _pantryRepository = pantryRepository;
        _domainEventDispatcher = domainEventDispatcher;
        _userContext = userContext;
    }

    public async Task HandleAsync(FinishShoppingListCommand command, CancellationToken cancellationToken = default)
    {
        var profileId = _userContext.ActiveProfileId;
        var listName = string.IsNullOrEmpty(command.ListName) ? "Geral" : command.ListName;

        var allListItems = await _shoppingItemRepository.FindAsync(s =>
            s.ProfileId == profileId &&
            (s.ListName == listName || (listName == "Geral" && (s.ListName == null || s.ListName == ""))));

        var checkedSet = new HashSet<string>(command.CheckedIds);
        var checkedItems = allListItems.Where(s => s.Id != null && checkedSet.Contains(s.Id)).ToList();

        foreach (var shoppingItem in checkedItems)
        {
            var nameLower = shoppingItem.Name.Trim().ToLowerInvariant();
            var existing = await _pantryRepository.FindOneAsync(p =>
                p.ProfileId == profileId && p.Name.ToLower().Trim() == nameLower);

            if (existing != null)
            {
                existing.Quantity += shoppingItem.Quantity;
                if (shoppingItem.Price.HasValue && shoppingItem.Price > 0)
                    existing.Price = shoppingItem.Price;
                existing.UpdatedAt = DateTime.UtcNow;
                await _pantryRepository.UpdateAsync(existing.Id!, existing);
            }
            else
            {
                var newPantryItem = new PantryItem
                {
                    Id = Guid.NewGuid().ToString(),
                    Name = shoppingItem.Name.Trim(),
                    Quantity = shoppingItem.Quantity,
                    Unit = shoppingItem.Unit,
                    Price = shoppingItem.Price,
                    ProfileId = profileId,
                    ExpirationDate = null,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow,
                };
                await _pantryRepository.CreateAsync(newPantryItem);
            }
        }

        await _shoppingItemRepository.DeleteManyAsync(s =>
            s.ProfileId == profileId &&
            (s.ListName == listName || (listName == "Geral" && (s.ListName == null || s.ListName == ""))));

        var fId = _userContext.FamilyId ?? _userContext.UserId;
        var userId = _userContext.UserId;
        var userName = _userContext.UserName ?? _userContext.UserEmail ?? "Usuário";
        _domainEventDispatcher.Publish(new ShoppingListFinishedEvent(
            listName, checkedItems.Count, allListItems.Count, fId, userId, userName));
    }
}
