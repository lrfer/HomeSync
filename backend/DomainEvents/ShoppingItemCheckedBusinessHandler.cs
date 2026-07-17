using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using HomeSync.Api.Architecture.Events;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;

namespace HomeSync.Api.DomainEvents;

public class ShoppingItemCheckedBusinessHandler : IDomainEventHandler<ShoppingItemCheckedEvent>
{
    private readonly IRepository<PurchaseHistory> _purchaseHistoryRepository;
    private readonly AppDbContext _dbContext;
    private readonly ILogger<ShoppingItemCheckedBusinessHandler> _logger;

    public ShoppingItemCheckedBusinessHandler(
        IRepository<PurchaseHistory> purchaseHistoryRepository,
        AppDbContext dbContext,
        ILogger<ShoppingItemCheckedBusinessHandler> logger)
    {
        _purchaseHistoryRepository = purchaseHistoryRepository;
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task HandleAsync(ShoppingItemCheckedEvent ev, CancellationToken ct = default)
    {
        if (!ev.IsChecked || string.IsNullOrEmpty(ev.ItemName)) return;

        var cleanName = ev.ItemName.Trim();
        var lowerName = cleanName.ToLowerInvariant();

        await IncrementCatalogFrequencyAsync(lowerName, ct);
        await UpdatePurchaseHistoryAsync(cleanName, ev.ActiveProfileId, ct);

        // R20-B6: o commit é feito UMA vez pelo BackgroundEventProcessor.DispatchEventAsync, no
        // mesmo escopo/DbContext. Comitar aqui fazia flush intermediário das gravações de OUTROS
        // handlers do mesmo evento (ex.: auditoria), quebrando a atomicidade "todos numa transação".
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
