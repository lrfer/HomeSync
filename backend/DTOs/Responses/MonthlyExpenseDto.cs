namespace HomeSync.Api.DTOs.Responses;

/// <summary>
/// Total gasto em um mês específico (para gráfico de barras mês a mês).
/// </summary>
public class MonthlyExpenseDto
{
    /// <summary>Rótulo do mês (ex: "Jun/26").</summary>
    public string Label { get; set; } = string.Empty;

    /// <summary>Ano (ex: 2026).</summary>
    public int Year { get; set; }

    /// <summary>Mês numérico 1–12.</summary>
    public int Month { get; set; }

    /// <summary>Total gasto no mês (soma de Price × Quantity de itens marcados).</summary>
    public double TotalSpent { get; set; }

    /// <summary>Número de itens comprados no mês.</summary>
    public int ItemCount { get; set; }
}
