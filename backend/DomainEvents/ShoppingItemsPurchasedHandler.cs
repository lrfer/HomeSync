using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using HomeSync.Api.Architecture.Events;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;

namespace HomeSync.Api.DomainEvents;

/// <summary>
/// Alimenta o histórico de recompra (<see cref="PurchaseHistory"/>) e a frequência do catálogo a
/// partir dos itens efetivamente COMPRADOS. Sucessor do antigo <c>ShoppingItemCheckedBusinessHandler</c>,
/// que reagia a cada marcação: marcar/desmarcar inflava <c>TimesBought</c> sem compra nenhuma.
/// </summary>
public class ShoppingItemsPurchasedHandler : IDomainEventHandler<ShoppingItemsPurchasedEvent>
{
    private readonly IRepository<PurchaseHistory> _purchaseHistoryRepository;
    private readonly AppDbContext _dbContext;
    private readonly ILogger<ShoppingItemsPurchasedHandler> _logger;

    public ShoppingItemsPurchasedHandler(
        IRepository<PurchaseHistory> purchaseHistoryRepository,
        AppDbContext dbContext,
        ILogger<ShoppingItemsPurchasedHandler> logger)
    {
        _purchaseHistoryRepository = purchaseHistoryRepository;
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task HandleAsync(ShoppingItemsPurchasedEvent ev, CancellationToken ct = default)
    {
        if (ev.ItemNames == null || ev.ItemNames.Count == 0) return;

        // Nomes repetidos na mesma compra ("café" e "Café") contam UMA vez — e evitam que o
        // segundo FindOne (que consulta o banco, não o ChangeTracker) crie uma linha duplicada
        // que estouraria o índice único (ProfileId, Name citext) no commit.
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var rawName in ev.ItemNames)
        {
            if (string.IsNullOrWhiteSpace(rawName)) continue;
            var cleanName = rawName.Trim();
            if (!seen.Add(cleanName)) continue;

            var lowerName = cleanName.ToLowerInvariant();
            await IncrementCatalogFrequencyAsync(lowerName, ct);
            await UpdatePurchaseHistoryAsync(cleanName, ev.ActiveProfileId, ct);
        }

        // R20-B6: o commit é feito UMA vez pelo BackgroundEventProcessor.DispatchEventAsync, no
        // mesmo escopo/DbContext.
    }

    private async Task IncrementCatalogFrequencyAsync(string lowerName, CancellationToken ct)
    {
        try
        {
            var ingBase = await _dbContext.BaseIngredients
                .FirstOrDefaultAsync(i => i.Name.ToLower() == lowerName, ct);

            if (ingBase != null)
            {
                ingBase.UsageFrequency++;
                return;
            }

            var syn = await _dbContext.Synonyms
                .Include(s => s.BaseIngredient)
                .FirstOrDefaultAsync(s => s.Term.ToLower() == lowerName, ct);

            if (syn?.BaseIngredient != null)
                syn.BaseIngredient.UsageFrequency++;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Falha ao atualizar UsageFrequency para o item '{Name}'", lowerName);
        }
    }

    private async Task UpdatePurchaseHistoryAsync(string cleanName, string? activeProfileId, CancellationToken ct)
    {
        try
        {
            var historyEntry = await _purchaseHistoryRepository.FindOneAsync(h =>
                h.Name.ToLower() == cleanName.ToLower() &&
                h.ProfileId == activeProfileId);

            if (historyEntry != null)
            {
                historyEntry.TimesBought++;
                historyEntry.LastBoughtAt = DateTime.UtcNow;
                _purchaseHistoryRepository.Update(historyEntry.Id!, historyEntry);
            }
            else
            {
                await _purchaseHistoryRepository.CreateAsync(new PurchaseHistory
                {
                    Id = Guid.NewGuid().ToString(),
                    Name = cleanName,
                    ProfileId = activeProfileId,
                    TimesBought = 1,
                    LastBoughtAt = DateTime.UtcNow
                });
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Falha ao atualizar PurchaseHistory para o item '{Name}'", cleanName);
        }
    }
}
