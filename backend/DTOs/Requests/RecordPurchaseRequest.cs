using System;
using System.Collections.Generic;

namespace HomeSync.Api.DTOs.Requests;

/// <summary>Uma linha de compra vinda de fora da lista (nota fiscal/OCR ou manual).</summary>
public class RecordPurchaseItemRequest
{
    public string Name { get; set; } = string.Empty;
    public double Quantity { get; set; }
    public string Unit { get; set; } = "un";
    public decimal? Price { get; set; }

    /// <summary>Tipo do item na despensa (Food, Hygiene, Cleaning, Others). Nulo = Food.</summary>
    public string? PantryType { get; set; }

    /// <summary>Só na substituição de itens (conciliação): falso = comprado fora da lista.</summary>
    public bool? WasPlanned { get; set; }

    public string? SourceShoppingItemId { get; set; }
}

/// <summary>Registra uma compra que não passou pela lista, abastecendo a despensa.</summary>
public class RecordPurchaseRequest
{
    /// <summary>Escopo (tag) em que a compra entra. Nulo = "Geral".</summary>
    public string? ScopeTagId { get; set; }

    /// <summary>Data da compra (da nota). Nulo = agora.</summary>
    public DateTime? PurchasedAt { get; set; }

    /// <summary>Origem, só para auditoria: "receipt" (OCR) ou "manual".</summary>
    public string? Source { get; set; }

    public List<RecordPurchaseItemRequest> Items { get; set; } = new();
}

/// <summary>Substitui as linhas de uma compra pelo resultado da conciliação com a nota.</summary>
public class ReplacePurchaseRecordItemsRequest
{
    public List<RecordPurchaseItemRequest> Items { get; set; } = new();
}

/// <summary>Marca/desmarca um item da lista como comprado.</summary>
public class SetCheckedRequest
{
    public bool IsChecked { get; set; }
}
