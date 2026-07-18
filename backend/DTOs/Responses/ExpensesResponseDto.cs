using System;
using System.Collections.Generic;

namespace HomeSync.Api.DTOs.Responses;

public class ExpensesResponseDto
{
    public double TotalSpent { get; set; }

    /// <summary>Parcela comprada FORA da lista — o "R$ X em itens fora da lista" da aba Gastos.</summary>
    public double UnplannedSpent { get; set; }

    /// <summary>Compras do período, da mais recente para a mais antiga.</summary>
    public List<PurchaseRecordDto> Records { get; set; } = new();
}

/// <summary>Uma compra concluída (D9: pode haver várias no mesmo dia).</summary>
public class PurchaseRecordDto
{
    public string? Id { get; set; }
    public DateTime PurchasedAt { get; set; }
    public string? ScopeTagId { get; set; }
    public string? ScopeName { get; set; }
    public string? FinishedByUserId { get; set; }
    public string? FinishedByUserName { get; set; }
    public double TotalSpent { get; set; }
    public List<PurchaseRecordItemDto> Items { get; set; } = new();
}

public class PurchaseRecordItemDto
{
    public string Name { get; set; } = string.Empty;
    public double Quantity { get; set; }
    public string Unit { get; set; } = "un";
    public decimal? Price { get; set; }
    /// <summary>Falso = comprado fora da lista.</summary>
    public bool WasPlanned { get; set; }
    public string? SourceShoppingItemId { get; set; }
}
