using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Architecture.Events;
using HomeSync.Api.Hubs;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;

namespace HomeSync.Api.DomainEvents;

public class RecipeCookedEventHandler : IDomainEventHandler<RecipeCookedEvent>
{
    private readonly IRepository<PantryItem> _pantryRepository;
    private readonly IRepository<FamilyAuditLog> _auditLogRepository;
    private readonly IUnitConverterService _unitConverterService;
    private readonly IHubContext<SyncHub> _hubContext;
    private readonly IPostCommitQueue _postCommit;
    private readonly ILogger<RecipeCookedEventHandler> _logger;

    public RecipeCookedEventHandler(
        IRepository<PantryItem> pantryRepository,
        IRepository<FamilyAuditLog> auditLogRepository,
        IUnitConverterService unitConverterService,
        IHubContext<SyncHub> hubContext,
        IPostCommitQueue postCommit,
        ILogger<RecipeCookedEventHandler> logger)
    {
        _pantryRepository = pantryRepository;
        _auditLogRepository = auditLogRepository;
        _unitConverterService = unitConverterService;
        _hubContext = hubContext;
        _postCommit = postCommit;
        _logger = logger;
    }

    public async Task HandleAsync(RecipeCookedEvent domainEvent, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Processando RecipeCookedEvent para a receita '{RecipeTitle}'...", domainEvent.RecipeTitle);

        var profileId = domainEvent.ProfileId;
        if (string.IsNullOrEmpty(profileId))
        {
            _logger.LogWarning("ProfileId vazio no evento de receita. Abortando processamento.");
            return;
        }

        var spec = new Repositories.Specifications.PantryItemsByProfileSpec(profileId);
        var pantryItems = await _pantryRepository.FindAsync(spec, cancellationToken);

        var actionsLog = new List<string>();

        foreach (var ing in domainEvent.Ingredients)
        {
            var requiredQty = ing.Quantity * domainEvent.Multiplier;
            var cleanIngName = ing.Name.ToLowerInvariant().Trim();

            var matchedItem = pantryItems.FirstOrDefault(p => p.Name.ToLowerInvariant().Trim() == cleanIngName)
                ?? pantryItems.FirstOrDefault(p => p.MatchPatterns != null && p.MatchPatterns.Any(pat => pat.ToLowerInvariant().Trim() == cleanIngName));

            if (matchedItem != null && matchedItem.Id != null)
            {
                double finalRequiredQty = requiredQty;
                if (!string.Equals(ing.Unit, matchedItem.Unit, StringComparison.OrdinalIgnoreCase))
                {
                    finalRequiredQty = _unitConverterService.Convert(ing.Name, requiredQty, ing.Unit, matchedItem.Unit);
                }

                double deductQty = Math.Min(matchedItem.Quantity, finalRequiredQty);
                if (deductQty > 0)
                {
                    // R17-B1: deduz no MESMO DbContext do handler (item já rastreado via FindAsync acima).
                    // O commit do DomainEventDispatcher persiste TODAS as baixas numa única transação.
                    matchedItem.DeductQuantity(deductQty);
                    _pantryRepository.Update(matchedItem.Id, matchedItem);
                    actionsLog.Add($"{deductQty} {matchedItem.Unit} de {matchedItem.Name}");
                }
            }
        }

        string actionText = $"cozinhou a receita '{domainEvent.RecipeTitle}' ({domainEvent.Servings} porção/porções)";
        if (actionsLog.Count > 0)
        {
            actionText += $", dando baixa em: {string.Join(", ", actionsLog)}";
        }

        if (!string.IsNullOrEmpty(domainEvent.UserId))
        {
            await _auditLogRepository.CreateAsync(new FamilyAuditLog
            {
                FamilyId = profileId,
                UserId = domainEvent.UserId,
                UserName = domainEvent.UserName,
                Action = actionText,
                CreatedAt = DateTime.UtcNow
            }, cancellationToken);
        }

        // O aviso "PantryUpdated" só pode sair DEPOIS do commit — antes o controller o mandava
        // na hora do POST, e o cliente recarregava a despensa ainda sem a baixa.
        if (actionsLog.Count > 0)
        {
            _postCommit.Enqueue(() => _hubContext.Clients.Group(profileId).SendAsync("PantryUpdated", cancellationToken));
        }
    }
}
