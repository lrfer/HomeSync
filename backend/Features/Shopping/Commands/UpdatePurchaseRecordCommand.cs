using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Exceptions;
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

internal static class PurchaseRecordGuard
{
    /// <summary>Carrega a compra validando dono e índice — os dois vêm do cliente.</summary>
    internal static async Task<PurchaseRecord> LoadOwnedAsync(
        IRepository<PurchaseRecord> records,
        IUserContext userContext,
        string recordId,
        int itemIndex,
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
