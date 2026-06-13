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

// --- Commands ---

public record CreateShoppingItemCommand(ShoppingItem Item) : ICommand<ShoppingItem>;

public record CreateShoppingItemsBatchCommand(List<ShoppingItem> Items) : ICommand;

public record UpdateShoppingItemCommand(string Id, ShoppingItem Item) : ICommand;

public record DeleteShoppingItemCommand(string Id) : ICommand;

public record ClearCompletedShoppingItemsCommand : ICommand;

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
    private readonly HomeSync.Api.Repositories.Sqlite.AppDbContext _dbContext;

    public UpdateShoppingItemCommandHandler(
        IRepository<ShoppingItem> shoppingItemRepository,
        IRepository<PurchaseHistory> purchaseHistoryRepository,
        IDomainEventDispatcher domainEventDispatcher,
        IUserContext userContext,
        HomeSync.Api.Repositories.Sqlite.AppDbContext dbContext)
    {
        _shoppingItemRepository = shoppingItemRepository;
        _purchaseHistoryRepository = purchaseHistoryRepository;
        _domainEventDispatcher = domainEventDispatcher;
        _userContext = userContext;
        _dbContext = dbContext;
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
                        
                        // Increment FrequenciaUso in IngredienteBase
                        var lowerName = cleanName.ToLowerInvariant();
                        var ingBase = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.FirstOrDefaultAsync(
                            _dbContext.IngredientesBases, i => i.Name.ToLower() == lowerName, cancellationToken);
                        
                        if (ingBase != null)
                        {
                            ingBase.FrequenciaUso++;
                        }
                        else
                        {
                            var syn = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.FirstOrDefaultAsync(
                                Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.Include(_dbContext.Sinonimos, s => s.IngredienteBase),
                                s => s.Termo.ToLower() == lowerName, cancellationToken);
                            
                            if (syn != null && syn.IngredienteBase != null)
                            {
                                syn.IngredienteBase.FrequenciaUso++;
                            }
                        }
                        await _dbContext.SaveChangesAsync(cancellationToken);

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
                        Console.WriteLine($"Error updating PurchaseHistory/FrequenciaUso: {ex.Message}");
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
