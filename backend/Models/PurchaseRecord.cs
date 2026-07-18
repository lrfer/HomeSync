using System;
using System.Collections.Generic;

namespace HomeSync.Api.Models;

/// <summary>
/// Uma compra concluída. Existe porque o histórico de gastos era lido dos próprios
/// <see cref="ShoppingItem"/> marcados — e finalizar apagava esses itens, levando o histórico
/// junto. A conciliação de nota casa por DIA, e um dia pode ter vários registros (duas pessoas,
/// dois mercados, duas notas — D9).
/// </summary>
public class PurchaseRecord : IEntity
{
    public string? Id { get; set; }

    public uint Version { get; set; }

    public string? ProfileId { get; set; }

    public DateTime PurchasedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Escopo finalizado. Nulo = a lista inteira.</summary>
    public string? ScopeTagId { get; set; }

    /// <summary>Nome do escopo no momento da compra — sobrevive a renomear/apagar a tag.</summary>
    public string? ScopeName { get; set; }

    public string? FinishedByUserId { get; set; }

    public string? FinishedByUserName { get; set; }

    public List<PurchaseRecordItem> Items { get; set; } = new();

    /// <summary>Total da compra, calculado na finalização (preço × quantidade de cada item).</summary>
    public double TotalSpent { get; set; }
}

/// <summary>Linha de uma compra. Guarda o que foi comprado no momento da compra, não uma FK viva.</summary>
public class PurchaseRecordItem
{
    public string Name { get; set; } = string.Empty;

    public double Quantity { get; set; }

    public string Unit { get; set; } = "un";

    public decimal? Price { get; set; }

    /// <summary>
    /// Falso = item comprado FORA da lista (entrou durante a compra). Alimenta o "R$ X em itens
    /// fora da lista" da aba de gastos.
    /// </summary>
    public bool WasPlanned { get; set; } = true;

    /// <summary>Item de origem, quando havia um. Serve de âncora para a conciliação de nota.</summary>
    public string? SourceShoppingItemId { get; set; }
}
