using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Models;
using HomeSync.Api.Models.Nutrition;
using HomeSync.Api.Repositories;
using HomeSync.Api.DomainEvents;
using HomeSync.Api.Architecture.Events;
using HomeSync.Api.Services;

namespace HomeSync.Api.Features.Shopping;

// --- Commands ---

public record CreateShoppingItemCommand(ShoppingItem Item) : ICommand<ShoppingItem>;

public record CreateShoppingItemsBatchCommand(List<ShoppingItem> Items) : ICommand;

public record UpdateShoppingItemCommand(string Id, ShoppingItem Item) : ICommand;

public record DeleteShoppingItemCommand(string Id) : ICommand;

public record ClearCompletedShoppingItemsCommand : ICommand;

/// <summary>
/// Finaliza uma lista de compras: abastece a dispensa com os itens marcados e remove todos os itens da lista.
/// </summary>
public record FinishShoppingListCommand(string ListName, IReadOnlyList<string> CheckedIds) : ICommand;

// --- Handlers ---

public class CreateShoppingItemCommandHandler : ICommandHandler<CreateShoppingItemCommand, ShoppingItem>
{
    private readonly IRepository<ShoppingItem> _shoppingItemRepository;
    private readonly IDomainEventDispatcher _domainEventDispatcher;
    private readonly IUserContext _userContext;

    public CreateShoppingItemCommandHandler(
        IRepository<ShoppingItem> shoppingItemRepository, 
        IDomainEventDispatcher domainEventDispatcher,
        IUserContext userContext)
    {
        _shoppingItemRepository = shoppingItemRepository;
        _domainEventDispatcher = domainEventDispatcher;
        _userContext = userContext;
    }

    public async Task<ShoppingItem> HandleAsync(CreateShoppingItemCommand command, CancellationToken cancellationToken = default)
    {
        var item = command.Item;
        item.ProfileId = _userContext.ActiveProfileId;
        item.CreatedAt = DateTime.UtcNow;
        await _shoppingItemRepository.CreateAsync(item);

        var profileId = _userContext.FamilyId ?? _userContext.UserId;
        var userId = _userContext.UserId;
        var userName = _userContext.UserName ?? _userContext.UserEmail ?? "Usuário";
        _domainEventDispatcher.Publish(new ShoppingItemCreatedEvent(item.Name, item.Quantity, item.Unit, profileId, userId, userName));

        return item;
    }
}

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
        }
        await _shoppingItemRepository.CreateBatchAsync(items);

        var fId = _userContext.FamilyId ?? _userContext.UserId;
        var userId = _userContext.UserId;
        var userName = _userContext.UserName ?? _userContext.UserEmail ?? "Usuário";
        _domainEventDispatcher.Publish(new ShoppingItemsBatchImportedEvent(items.Count, fId, userId, userName));
    }
}

public class UpdateShoppingItemCommandHandler : ICommandHandler<UpdateShoppingItemCommand>
{
    private readonly IRepository<ShoppingItem> _shoppingItemRepository;
    private readonly IRepository<PurchaseHistory> _purchaseHistoryRepository;
    private readonly IDomainEventDispatcher _domainEventDispatcher;
    private readonly IUserContext _userContext;
    private readonly AppDbContext _dbContext;
    private readonly ILogger<UpdateShoppingItemCommandHandler> _logger;

    public UpdateShoppingItemCommandHandler(
        IRepository<ShoppingItem> shoppingItemRepository,
        IRepository<PurchaseHistory> purchaseHistoryRepository,
        IDomainEventDispatcher domainEventDispatcher,
        IUserContext userContext,
        AppDbContext dbContext,
        ILogger<UpdateShoppingItemCommandHandler> logger)
    {
        _shoppingItemRepository = shoppingItemRepository;
        _purchaseHistoryRepository = purchaseHistoryRepository;
        _domainEventDispatcher = domainEventDispatcher;
        _userContext = userContext;
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task HandleAsync(UpdateShoppingItemCommand command, CancellationToken cancellationToken = default)
    {
        var item = command.Item;
        item.ProfileId = _userContext.ActiveProfileId;
        var existing = await _shoppingItemRepository.GetByIdAsync(command.Id);
        
        var fId = _userContext.FamilyId ?? _userContext.UserId;
        var userId = _userContext.UserId;
        var userName = _userContext.UserName ?? _userContext.UserEmail ?? "Usuário";

        if (existing != null)
        {
            if (existing.IsChecked != item.IsChecked)
            {
                existing.ToggleChecked(item.IsChecked);
                item.IsChecked = existing.IsChecked;
                item.CheckedAt = existing.CheckedAt;
                _domainEventDispatcher.Publish(new ShoppingItemCheckedEvent(item.Name, item.IsChecked, fId, userId, userName));

                if (item.IsChecked && !string.IsNullOrEmpty(item.Name))
                {
                    try
                    {
                        var cleanName = item.Name.Trim();
                        var activeProfileId = _userContext.ActiveProfileId;
                        
                        // Incrementa UsageFrequency no catálogo local
                        var lowerName = cleanName.ToLowerInvariant();
                        var ingBase = await _dbContext.BaseIngredients
                            .FirstOrDefaultAsync(i => i.Name.ToLower() == lowerName, cancellationToken);

                        if (ingBase != null)
                        {
                            ingBase.UsageFrequency++;
                        }
                        else
                        {
                            var syn = await _dbContext.Synonyms
                                .Include(s => s.BaseIngredient)
                                .FirstOrDefaultAsync(s => s.Term.ToLower() == lowerName, cancellationToken);

                            if (syn != null && syn.BaseIngredient != null)
                            {
                                syn.BaseIngredient.UsageFrequency++;
                            }
                        }
                        var historyEntry = await _purchaseHistoryRepository.FindOneAsync(h =>
                            h.Name.ToLower() == cleanName.ToLower() && 
                            h.ProfileId == activeProfileId);
                            
                        if (historyEntry != null)
                        {
                            historyEntry.TimesBought++;
                            historyEntry.LastBoughtAt = DateTime.UtcNow;
                            await _purchaseHistoryRepository.UpdateAsync(historyEntry.Id!, historyEntry);
                        }
                        else
                        {
                            var newHistory = new PurchaseHistory
                            {
                                Id = Guid.NewGuid().ToString(),
                                Name = cleanName,
                                ProfileId = activeProfileId,
                                TimesBought = 1,
                                LastBoughtAt = DateTime.UtcNow
                            };
                            await _purchaseHistoryRepository.CreateAsync(newHistory);
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Falha ao atualizar PurchaseHistory/UsageFrequency para o item {Name}", item.Name);
                    }
                }
            }
            else
            {
                _domainEventDispatcher.Publish(new ShoppingItemEditedEvent(item.Name, fId, userId, userName));
            }
        }
        await _shoppingItemRepository.UpdateAsync(command.Id, item);
    }
}

public class DeleteShoppingItemCommandHandler : ICommandHandler<DeleteShoppingItemCommand>
{
    private readonly IRepository<ShoppingItem> _shoppingItemRepository;
    private readonly IDomainEventDispatcher _domainEventDispatcher;
    private readonly IUserContext _userContext;

    public DeleteShoppingItemCommandHandler(
        IRepository<ShoppingItem> shoppingItemRepository,
        IDomainEventDispatcher domainEventDispatcher,
        IUserContext userContext)
    {
        _shoppingItemRepository = shoppingItemRepository;
        _domainEventDispatcher = domainEventDispatcher;
        _userContext = userContext;
    }

    public async Task HandleAsync(DeleteShoppingItemCommand command, CancellationToken cancellationToken = default)
    {
        var existing = await _shoppingItemRepository.GetByIdAsync(command.Id);
        if (existing != null)
        {
            await _shoppingItemRepository.DeleteAsync(command.Id);
            var fId = _userContext.FamilyId ?? _userContext.UserId;
            var userId = _userContext.UserId;
            var userName = _userContext.UserName ?? _userContext.UserEmail ?? "Usuário";
            _domainEventDispatcher.Publish(new ShoppingItemDeletedEvent(existing.Name, fId, userId, userName));
        }
    }
}

public class ClearCompletedShoppingItemsCommandHandler : ICommandHandler<ClearCompletedShoppingItemsCommand>
{
    private readonly IRepository<ShoppingItem> _shoppingItemRepository;
    private readonly IDomainEventDispatcher _domainEventDispatcher;
    private readonly IUserContext _userContext;

    public ClearCompletedShoppingItemsCommandHandler(
        IRepository<ShoppingItem> shoppingItemRepository,
        IDomainEventDispatcher domainEventDispatcher,
        IUserContext userContext)
    {
        _shoppingItemRepository = shoppingItemRepository;
        _domainEventDispatcher = domainEventDispatcher;
        _userContext = userContext;
    }

    public async Task HandleAsync(ClearCompletedShoppingItemsCommand command, CancellationToken cancellationToken = default)
    {
        var profileId = _userContext.ActiveProfileId;
        await _shoppingItemRepository.DeleteManyAsync(s =>
            s.IsChecked == true &&
            (string.IsNullOrEmpty(profileId) || s.ProfileId == profileId));

        var fId = _userContext.FamilyId ?? _userContext.UserId;
        var userId = _userContext.UserId;
        var userName = _userContext.UserName ?? _userContext.UserEmail ?? "Usuário";
        _domainEventDispatcher.Publish(new ShoppingItemsClearedEvent(fId, userId, userName));
    }
}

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
