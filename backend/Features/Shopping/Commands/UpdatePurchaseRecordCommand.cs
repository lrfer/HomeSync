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
/// Corrige uma linha de uma compra já registrada (preço lido errado, quantidade, nome).
/// O total do registro é recalculado a partir das linhas — nunca aceito do cliente.
/// </summary>
public record UpdatePurchaseRecordItemCommand(
    string RecordId,
    int ItemIndex,
    string Name,
    double Quantity,
    string Unit,
    decimal? Price) : ICommand;

/// <summary>Remove uma linha da compra (item que não foi comprado, duplicata lida pelo OCR).</summary>
public record DeletePurchaseRecordItemCommand(string RecordId, int ItemIndex) : ICommand;

/// <summary>
/// Substitui TODAS as linhas de uma compra pelo resultado da conciliação com a nota fiscal:
/// quantidades/preços lidos da nota, itens extras (fora da lista) e remoção do que não estava
/// na nota. Lista vazia apaga o registro. O total é recalculado.
/// A despensa acompanha a diferença: o que a nota mostra a MAIS entra, o que mostra a MENOS (ou
/// que não foi comprado) sai — a finalização já tinha abastecido pelo que a lista dizia.
/// </summary>
public record ReplacePurchaseRecordItemsCommand(string RecordId, IReadOnlyList<PurchaseRecordItem> Items) : ICommand;

public class UpdatePurchaseRecordItemCommandHandler : ICommandHandler<UpdatePurchaseRecordItemCommand>
{
    private readonly IRepository<PurchaseRecord> _records;
    private readonly IUserContext _userContext;

    public UpdatePurchaseRecordItemCommandHandler(IRepository<PurchaseRecord> records, IUserContext userContext)
    {
        _records = records;
        _userContext = userContext;
    }

    public async Task HandleAsync(UpdatePurchaseRecordItemCommand command, CancellationToken cancellationToken = default)
    {
        var record = await PurchaseRecordGuard.LoadOwnedAsync(_records, _userContext, command.RecordId, command.ItemIndex, cancellationToken);

        var item = record.Items[command.ItemIndex];
        item.Name = command.Name.Trim();
        item.Quantity = command.Quantity;
        item.Unit = command.Unit;
        item.Price = command.Price;

        // A lista é serializada como JSON: reatribuir garante que o EF veja a mudança.
        record.Items = new List<PurchaseRecordItem>(record.Items);
        record.TotalSpent = PurchaseRecordGuard.Total(record.Items);
        _records.Update(record.Id!, record);
    }
}

public class DeletePurchaseRecordItemCommandHandler : ICommandHandler<DeletePurchaseRecordItemCommand>
{
    private readonly IRepository<PurchaseRecord> _records;
    private readonly IUserContext _userContext;

    public DeletePurchaseRecordItemCommandHandler(IRepository<PurchaseRecord> records, IUserContext userContext)
    {
        _records = records;
        _userContext = userContext;
    }

    public async Task HandleAsync(DeletePurchaseRecordItemCommand command, CancellationToken cancellationToken = default)
    {
        var record = await PurchaseRecordGuard.LoadOwnedAsync(_records, _userContext, command.RecordId, command.ItemIndex, cancellationToken);

        var items = new List<PurchaseRecordItem>(record.Items);
        items.RemoveAt(command.ItemIndex);

        if (items.Count == 0)
        {
            // Compra sem nenhuma linha não é histórico de nada.
            await _records.DeleteAsync(record.Id!, cancellationToken);
            return;
        }

        record.Items = items;
        record.TotalSpent = PurchaseRecordGuard.Total(items);
        _records.Update(record.Id!, record);
    }
}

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
        var record = await PurchaseRecordGuard.LoadOwnedAsync(_records, _userContext, command.RecordId, cancellationToken);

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

        record.Items = items;
        record.TotalSpent = PurchaseRecordGuard.Total(items);
        _records.Update(record.Id!, record);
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

internal static class PurchaseRecordGuard
{
    /// <summary>Carrega a compra validando o dono — o id vem do cliente.</summary>
    internal static async Task<PurchaseRecord> LoadOwnedAsync(
        IRepository<PurchaseRecord> records,
        IUserContext userContext,
        string recordId,
        CancellationToken cancellationToken)
    {
        var record = await records.GetByIdAsync(recordId, cancellationToken);
        if (record == null)
        {
            throw new NotFoundException("error.purchaseRecordNotFound");
        }

        var profileId = userContext.ActiveProfileId;
        if (!string.IsNullOrEmpty(profileId) && record.ProfileId != profileId)
        {
            throw new ForbiddenException("error.accessDeniedNotYourProfile");
        }

        return record;
    }

    /// <summary>Carrega a compra validando dono e índice — os dois vêm do cliente.</summary>
    internal static async Task<PurchaseRecord> LoadOwnedAsync(
        IRepository<PurchaseRecord> records,
        IUserContext userContext,
        string recordId,
        int itemIndex,
        CancellationToken cancellationToken)
    {
        var record = await LoadOwnedAsync(records, userContext, recordId, cancellationToken);

        if (itemIndex < 0 || itemIndex >= record.Items.Count)
        {
            throw new BadRequestException("error.purchaseRecordItemNotFound");
        }

        return record;
    }

    /// <summary>
    /// Price é decimal (dinheiro) e Quantity é double (medida fracionária): o total é um
    /// agregado estimado em double, com cast explícito — mesma convenção do resto do módulo.
    /// </summary>
    internal static double Total(IEnumerable<PurchaseRecordItem> items) =>
        items.Sum(i => (double)(i.Price ?? 0m) * i.Quantity);
}
