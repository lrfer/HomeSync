using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Architecture.Events;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using Microsoft.Extensions.Logging;

namespace HomeSync.Api.DomainEvents;

public class ShoppingEventsHandler :
    IDomainEventHandler<ShoppingItemCreatedEvent>,
    IDomainEventHandler<ShoppingItemCheckedEvent>,
    IDomainEventHandler<ShoppingItemEditedEvent>,
    IDomainEventHandler<ShoppingItemDeletedEvent>,
    IDomainEventHandler<ShoppingItemsClearedEvent>,
    IDomainEventHandler<ShoppingItemsBatchImportedEvent>,
    IDomainEventHandler<ShoppingListFinishedEvent>,
    IDomainEventHandler<PurchaseRecordedEvent>
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    private readonly IRepository<FamilyAuditLog> _auditLogRepository;
    private readonly ILogger<ShoppingEventsHandler> _logger;

    public ShoppingEventsHandler(IRepository<FamilyAuditLog> auditLogRepository, ILogger<ShoppingEventsHandler> logger)
    {
        _auditLogRepository = auditLogRepository;
        _logger = logger;
    }

    private async Task LogAsync(string? profileId, string? userId, string userName, string action)
    {
        try
        {
            string famId = !string.IsNullOrEmpty(profileId) ? profileId : userId ?? string.Empty;
            if (!string.IsNullOrEmpty(famId) && !string.IsNullOrEmpty(userId))
            {
                await _auditLogRepository.CreateAsync(new FamilyAuditLog
                {
                    FamilyId = famId,
                    UserId = userId,
                    UserName = userName,
                    Action = action,
                    CreatedAt = DateTime.UtcNow
                });
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro ao gravar log de auditoria familiar em background.");
        }
    }

    public Task HandleAsync(ShoppingItemCreatedEvent ev, CancellationToken ct = default) =>
        LogAsync(ev.ProfileId, ev.UserId, ev.UserName, $"adicionou o item '{ev.ItemName}' ({ev.Quantity} {ev.Unit})");

    public Task HandleAsync(ShoppingItemCheckedEvent ev, CancellationToken ct = default) =>
        LogAsync(ev.ProfileId, ev.UserId, ev.UserName, ev.IsChecked ? $"marcou como comprado o item '{ev.ItemName}'" : $"desmarcou o item '{ev.ItemName}'");

    public Task HandleAsync(ShoppingItemEditedEvent ev, CancellationToken ct = default) =>
        LogAsync(ev.ProfileId, ev.UserId, ev.UserName, $"editou o item '{ev.ItemName}'");

    public Task HandleAsync(ShoppingItemDeletedEvent ev, CancellationToken ct = default) =>
        LogAsync(ev.ProfileId, ev.UserId, ev.UserName, $"excluiu o item '{ev.ItemName}'");

    public Task HandleAsync(ShoppingItemsClearedEvent ev, CancellationToken ct = default) =>
        LogAsync(ev.ProfileId, ev.UserId, ev.UserName, "limpou os itens marcados da lista de compras");

    public Task HandleAsync(ShoppingItemsBatchImportedEvent ev, CancellationToken ct = default) =>
        LogAsync(ev.ProfileId, ev.UserId, ev.UserName, $"adicionou {ev.Count} itens via importação");

    // Antes o evento de finalização era publicado mas ninguém o tratava: fechar a compra não
    // deixava rastro no histórico da família.
    public Task HandleAsync(ShoppingListFinishedEvent ev, CancellationToken ct = default) =>
        LogAsync(ev.ProfileId, ev.UserId, ev.UserName, $"finalizou a compra '{ev.ListName}' ({ev.CheckedCount} de {ev.TotalCount} itens)");

    public Task HandleAsync(PurchaseRecordedEvent ev, CancellationToken ct = default) =>
        LogAsync(ev.ProfileId, ev.UserId, ev.UserName,
            $"registrou uma compra em '{ev.ScopeName}' ({ev.ItemCount} itens, R$ {ev.TotalSpent.ToString("N2", PtBr)})");
}
