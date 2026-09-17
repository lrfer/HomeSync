using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Architecture.Events;
using HomeSync.Api.DomainEvents;
using HomeSync.Api.Exceptions;
using HomeSync.Api.Features.Shopping.Services;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;

namespace HomeSync.Api.Features.Shopping;

/// <summary>Uma linha comprada fora da lista (nota fiscal/OCR ou digitada à mão).</summary>
public record RecordPurchaseLine(string Name, double Quantity, string Unit, decimal? Price, string? PantryType);

/// <summary>
/// Registra uma compra que NÃO passou pela lista (nota fiscal lida por OCR, compra avulsa):
/// abastece a despensa e grava o <see cref="PurchaseRecord"/> na MESMA transação.
/// Antes o front criava itens de compra "já marcados" — o servidor zerava a flag (R20-B7), os
/// produtos entravam como pendentes na lista e nenhum registro de compra era gerado, então a
/// nota nunca aparecia na aba Gastos.
/// </summary>
public record RecordPurchaseCommand(
    string? ScopeTagId,
    DateTime? PurchasedAt,
    IReadOnlyList<RecordPurchaseLine> Items,
    string? Source) : ICommand<PurchaseRecord>;

public class RecordPurchaseCommandHandler : ICommandHandler<RecordPurchaseCommand, PurchaseRecord>
{
    private readonly IRepository<PurchaseRecord> _purchaseRecordRepository;
    private readonly IRepository<Tag> _tagRepository;
    private readonly IPantryRestockService _pantryRestock;
    private readonly IDomainEventDispatcher _domainEventDispatcher;
    private readonly IUserContext _userContext;

    public RecordPurchaseCommandHandler(
        IRepository<PurchaseRecord> purchaseRecordRepository,
        IRepository<Tag> tagRepository,
        IPantryRestockService pantryRestock,
        IDomainEventDispatcher domainEventDispatcher,
        IUserContext userContext)
    {
        _purchaseRecordRepository = purchaseRecordRepository;
        _tagRepository = tagRepository;
        _pantryRestock = pantryRestock;
        _domainEventDispatcher = domainEventDispatcher;
        _userContext = userContext;
    }

    public async Task<PurchaseRecord> HandleAsync(RecordPurchaseCommand command, CancellationToken cancellationToken = default)
    {
        var lines = (command.Items ?? Array.Empty<RecordPurchaseLine>())
            .Where(l => !string.IsNullOrWhiteSpace(l.Name) && l.Quantity > 0)
            .ToList();
        if (lines.Count == 0)
        {
            throw new BadRequestException("error.noItemSent");
        }

        var profileId = _userContext.GetRequiredActiveProfileId();

        var scopeName = Tag.DefaultName;
        if (!string.IsNullOrEmpty(command.ScopeTagId))
        {
            var scopeTag = await _tagRepository.GetByIdReadOnlyAsync(command.ScopeTagId, cancellationToken);
            if (scopeTag == null)
            {
                throw new NotFoundException("error.tagNotFound");
            }
            if (scopeTag.ProfileId != profileId)
            {
                throw new ForbiddenException("error.accessDeniedNotYourProfile");
            }
            scopeName = scopeTag.Name;
        }

        await _pantryRestock.RestockAsync(
            profileId,
            lines.Select(l => new RestockLine(l.Name.Trim(), l.Quantity, l.Unit, l.Price, l.PantryType)),
            cancellationToken);

        var record = new PurchaseRecord
        {
            Id = Guid.NewGuid().ToString(),
            ProfileId = profileId,
            PurchasedAt = ToUtc(command.PurchasedAt) ?? DateTime.UtcNow,
            ScopeTagId = command.ScopeTagId,
            ScopeName = scopeName,
            FinishedByUserId = _userContext.UserId,
            FinishedByUserName = _userContext.UserName ?? _userContext.UserEmail,
            TotalSpent = lines.Sum(l => (double)(l.Price ?? 0m) * l.Quantity),
            Items = lines.Select(l => new PurchaseRecordItem
            {
                Name = l.Name.Trim(),
                Quantity = l.Quantity,
                Unit = PantryRestockService.NormalizeUnit(l.Unit),
                Price = l.Price,
                // Veio de fora da lista: alimenta o "R$ X em itens fora da lista" da aba Gastos.
                WasPlanned = false,
                SourceShoppingItemId = null,
            }).ToList(),
        };
        await _purchaseRecordRepository.CreateAsync(record, cancellationToken);

        var fId = _userContext.FamilyId ?? _userContext.UserId;
        var userId = _userContext.UserId;
        var userName = _userContext.UserName ?? _userContext.UserEmail ?? "Usuário";
        _domainEventDispatcher.Publish(new ShoppingItemsPurchasedEvent(
            lines.Select(l => l.Name.Trim()).ToList(), profileId, userId));
        _domainEventDispatcher.Publish(new PurchaseRecordedEvent(
            scopeName, record.Items.Count, record.TotalSpent, command.Source, fId, userId, userName));

        return record;
    }

    // Postgres (timestamptz) exige Kind=Utc; o cliente manda ISO com "Z", mas um valor
    // Unspecified (ex.: "2026-09-16T12:00:00") também precisa entrar sem lançar.
    private static DateTime? ToUtc(DateTime? value)
    {
        if (value == null) return null;
        var dt = value.Value;
        return dt.Kind == DateTimeKind.Unspecified
            ? DateTime.SpecifyKind(dt, DateTimeKind.Utc)
            : dt.ToUniversalTime();
    }
}
