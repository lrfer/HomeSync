using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Exceptions;
using HomeSync.Api.Features.Shopping.Services;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.Services;

namespace HomeSync.Api.Features.Shopping;

/// <summary>
/// Substitui TODAS as linhas de uma compra pelo resultado da conciliação com a nota fiscal:
/// quantidades/preços lidos da nota, itens extras (fora da lista) e remoção do que não estava
/// na nota. Lista vazia apaga o registro. O total é recalculado — nunca aceito do cliente.
/// A despensa acompanha a diferença: o que a nota mostra a MAIS entra, o que mostra a MENOS (ou
/// que não foi comprado) sai — a finalização já tinha abastecido pelo que a lista dizia.
/// (Os antigos comandos de editar/apagar UMA linha por índice não tinham endpoint nem UI e
/// foram removidos; a conciliação cobre o caso.)
/// </summary>
public record ReplacePurchaseRecordItemsCommand(string RecordId, IReadOnlyList<PurchaseRecordItem> Items) : ICommand;

public class ReplacePurchaseRecordItemsCommandHandler : ICommandHandler<ReplacePurchaseRecordItemsCommand>
{
    private readonly IRepository<PurchaseRecord> _records;
    private readonly IPantryRestockService _pantryRestock;
    private readonly IUserContext _userContext;

    public ReplacePurchaseRecordItemsCommandHandler(
        IRepository<PurchaseRecord> records,
        IPantryRestockService pantryRestock,
        IUserContext userContext)
    {
        _records = records;
        _pantryRestock = pantryRestock;
        _userContext = userContext;
    }

    public async Task HandleAsync(ReplacePurchaseRecordItemsCommand command, CancellationToken cancellationToken = default)
    {
        var record = await LoadOwnedAsync(command.RecordId, cancellationToken);

        var items = (command.Items ?? Array.Empty<PurchaseRecordItem>())
            .Where(i => !string.IsNullOrWhiteSpace(i.Name) && i.Quantity > 0)
            .Select(i => new PurchaseRecordItem
            {
                Name = i.Name.Trim(),
                Quantity = i.Quantity,
                Unit = string.IsNullOrWhiteSpace(i.Unit) ? "un" : i.Unit,
                Price = i.Price,
                WasPlanned = i.WasPlanned,
                SourceShoppingItemId = i.SourceShoppingItemId,
            })
            .ToList();

        await ApplyPantryDeltaAsync(record.ProfileId, record.Items, items, cancellationToken);

        if (items.Count == 0)
        {
            await _records.DeleteAsync(record.Id!, cancellationToken);
            return;
        }

        // A lista é serializada como JSON: reatribuir garante que o EF veja a mudança.
        record.Items = items;
        record.TotalSpent = items.Sum(i => (double)(i.Price ?? 0m) * i.Quantity);
        _records.Update(record.Id!, record);
    }

    /// <summary>Carrega a compra validando o dono — o id vem do cliente.</summary>
    private async Task<PurchaseRecord> LoadOwnedAsync(string recordId, CancellationToken cancellationToken)
    {
        var record = await _records.GetByIdAsync(recordId, cancellationToken);
        if (record == null)
        {
            throw new NotFoundException("error.purchaseRecordNotFound");
        }

        var profileId = _userContext.GetRequiredActiveProfileId();
        if (record.ProfileId != profileId)
        {
            throw new ForbiddenException("error.accessDeniedNotYourProfile");
        }

        return record;
    }

    /// <summary>
    /// Compara as linhas antigas e novas por (nome, unidade normalizada): diferença positiva
    /// reabastece, negativa dá baixa. Item que sumiu da nota vira baixa total.
    /// </summary>
    private async Task ApplyPantryDeltaAsync(
        string? profileId,
        IEnumerable<PurchaseRecordItem> before,
        IEnumerable<PurchaseRecordItem> after,
        CancellationToken cancellationToken)
    {
        var oldTotals = Aggregate(before);
        var newTotals = Aggregate(after);

        var restock = new List<RestockLine>();
        var deduct = new List<RestockLine>();

        foreach (var key in oldTotals.Keys.Union(newTotals.Keys))
        {
            oldTotals.TryGetValue(key, out var oldLine);
            newTotals.TryGetValue(key, out var newLine);
            var oldQty = oldLine?.Quantity ?? 0;
            var newQty = newLine?.Quantity ?? 0;
            var delta = newQty - oldQty;
            var reference = newLine ?? oldLine!;

            if (delta > 0)
            {
                restock.Add(new RestockLine(reference.Name, delta, reference.Unit, newLine?.Price, null));
            }
            else if (delta < 0)
            {
                deduct.Add(new RestockLine(reference.Name, -delta, reference.Unit, null, null));
            }
        }

        if (restock.Count > 0) await _pantryRestock.RestockAsync(profileId, restock, cancellationToken);
        if (deduct.Count > 0) await _pantryRestock.DeductAsync(profileId, deduct, cancellationToken);
    }

    private sealed class AggregatedLine
    {
        public string Name { get; init; } = string.Empty;
        public string Unit { get; init; } = string.Empty;
        public double Quantity { get; set; }
        public decimal? Price { get; set; }
    }

    private static Dictionary<string, AggregatedLine> Aggregate(IEnumerable<PurchaseRecordItem> items)
    {
        var result = new Dictionary<string, AggregatedLine>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in items)
        {
            if (string.IsNullOrWhiteSpace(item.Name) || item.Quantity <= 0) continue;
            var unit = PantryRestockService.NormalizeUnit(item.Unit);
            var key = $"{item.Name.Trim().ToLowerInvariant()}|{unit}";
            if (!result.TryGetValue(key, out var line))
            {
                line = new AggregatedLine { Name = item.Name.Trim(), Unit = unit };
                result[key] = line;
            }
            line.Quantity += item.Quantity;
            if (item.Price.HasValue && item.Price > 0) line.Price = item.Price;
        }
        return result;
    }
}
