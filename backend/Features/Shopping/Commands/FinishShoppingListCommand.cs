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

/// <summary>
/// Finaliza uma compra: abastece a dispensa com os itens marcados e os remove da lista.
/// </summary>
/// <param name="ScopeTagId">
/// Escopo da compra. Uma tag principal cobre a si mesma e suas subtags; uma subtag cobre só ela.
/// Nulo = a lista inteira do perfil. Itens FORA do escopo não são tocados — é o que permite duas
/// pessoas fecharem compras diferentes ao mesmo tempo.
/// </param>
/// <param name="CheckedIds">Itens marcados como comprados.</param>
/// <param name="RemoveUnchecked">
/// D7: por padrão o que NÃO foi marcado PERMANECE na lista (antes, finalizar apagava tudo e
/// levava junto o que ninguém comprou). Só some se o usuário pedir explicitamente.
/// </param>
public record FinishShoppingListCommand(
    string? ScopeTagId,
    IReadOnlyList<string> CheckedIds,
    bool RemoveUnchecked = false) : ICommand;

public class FinishShoppingListCommandHandler : ICommandHandler<FinishShoppingListCommand>
{
    private readonly IRepository<ShoppingItem> _shoppingItemRepository;
    private readonly IRepository<PantryItem> _pantryRepository;
    private readonly IRepository<Tag> _tagRepository;
    private readonly IRepository<PurchaseRecord> _purchaseRecordRepository;
    private readonly IDomainEventDispatcher _domainEventDispatcher;
    private readonly ITagService _tagService;
    private readonly IUserContext _userContext;

    public FinishShoppingListCommandHandler(
        IRepository<ShoppingItem> shoppingItemRepository,
        IRepository<PantryItem> pantryRepository,
        IRepository<Tag> tagRepository,
        IRepository<PurchaseRecord> purchaseRecordRepository,
        IDomainEventDispatcher domainEventDispatcher,
        ITagService tagService,
        IUserContext userContext)
    {
        _shoppingItemRepository = shoppingItemRepository;
        _pantryRepository = pantryRepository;
        _tagRepository = tagRepository;
        _purchaseRecordRepository = purchaseRecordRepository;
        _domainEventDispatcher = domainEventDispatcher;
        _tagService = tagService;
        _userContext = userContext;
    }

    public async Task HandleAsync(FinishShoppingListCommand command, CancellationToken cancellationToken = default)
    {
        var profileId = _userContext.ActiveProfileId;

        List<ShoppingItem> itemsInScope;
        if (string.IsNullOrEmpty(command.ScopeTagId))
        {
            itemsInScope = await _shoppingItemRepository.FindAsync(s => s.ProfileId == profileId, cancellationToken);
        }
        else
        {
            var scopeIds = await _tagService.ExpandScopeAsync(command.ScopeTagId, cancellationToken);
            itemsInScope = await _shoppingItemRepository.FindAsync(
                s => s.ProfileId == profileId && s.TagId != null && scopeIds.Contains(s.TagId), cancellationToken);
        }

        // Ids que não estão mais na lista são ignorados em silêncio: são os "fantasmas" (D8) de
        // itens que outro comprador já finalizou. Reabastecer por eles duplicaria na dispensa.
        var checkedSet = new HashSet<string>(command.CheckedIds);
        var checkedItems = itemsInScope.Where(s => s.Id != null && checkedSet.Contains(s.Id)).ToList();

        foreach (var shoppingItem in checkedItems)
        {
            var nameLower = shoppingItem.Name.Trim().ToLowerInvariant();
            var existing = await _pantryRepository.FindOneAsync(p =>
                p.ProfileId == profileId && p.Name.ToLower().Trim() == nameLower, cancellationToken);

            if (existing != null)
            {
                existing.Quantity += shoppingItem.Quantity;
                if (shoppingItem.Price.HasValue && shoppingItem.Price > 0)
                    existing.Price = shoppingItem.Price;
                existing.UpdatedAt = DateTime.UtcNow;
                _pantryRepository.Update(existing.Id!, existing);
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
                await _pantryRepository.CreateAsync(newPantryItem, cancellationToken);
            }
        }

        // O log de auditoria e o registro de compra mostram o NOME do escopo, não o id da tag.
        var scopeName = Tag.DefaultName;
        if (!string.IsNullOrEmpty(command.ScopeTagId))
        {
            var scopeTag = await _tagRepository.GetByIdReadOnlyAsync(command.ScopeTagId, cancellationToken);
            if (scopeTag != null) scopeName = scopeTag.Name;
        }

        // Registro de compra ANTES do delete: é dele que a aba Gastos passa a viver. Antes os
        // gastos eram lidos dos próprios itens marcados, então finalizar apagava o histórico.
        if (checkedItems.Count > 0)
        {
            await _purchaseRecordRepository.CreateAsync(new PurchaseRecord
            {
                Id = Guid.NewGuid().ToString(),
                ProfileId = profileId,
                PurchasedAt = DateTime.UtcNow,
                ScopeTagId = command.ScopeTagId,
                ScopeName = scopeName,
                FinishedByUserId = _userContext.UserId,
                FinishedByUserName = _userContext.UserName ?? _userContext.UserEmail,
                // Price é decimal (dinheiro) e Quantity é double (medida fracionária): o total é
                // um agregado estimado, em double, com cast explícito — mesma convenção do resto.
                TotalSpent = checkedItems.Sum(i => (double)(i.Price ?? 0m) * i.Quantity),
                Items = checkedItems.Select(i => new PurchaseRecordItem
                {
                    Name = i.Name,
                    Quantity = i.Quantity,
                    Unit = i.Unit,
                    Price = i.Price,
                    WasPlanned = true,
                    SourceShoppingItemId = i.Id,
                }).ToList(),
            }, cancellationToken);
        }

        // D7: só os marcados saem. O delete é por Id — nunca por escopo — para que um item
        // criado por outro comprador DEPOIS desta sessão começar não seja levado junto.
        var idsToDelete = checkedItems.Select(s => s.Id!).ToList();
        if (command.RemoveUnchecked)
        {
            idsToDelete.AddRange(itemsInScope.Where(s => s.Id != null && !checkedSet.Contains(s.Id)).Select(s => s.Id!));
        }

        if (idsToDelete.Count > 0)
        {
            await _shoppingItemRepository.DeleteManyAsync(s => s.Id != null && idsToDelete.Contains(s.Id), cancellationToken);
        }

        var fId = _userContext.FamilyId ?? _userContext.UserId;
        var userId = _userContext.UserId;
        var userName = _userContext.UserName ?? _userContext.UserEmail ?? "Usuário";
        _domainEventDispatcher.Publish(new ShoppingListFinishedEvent(
            scopeName, checkedItems.Count, itemsInScope.Count, fId, userId, userName));
    }
}
