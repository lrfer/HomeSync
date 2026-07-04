namespace HomeSync.Api.DTOs.Responses;

/// <summary>
/// Sugestão proativa de recompra gerada a partir do histórico de compras do perfil.
/// </summary>
public class SmartShoppingSuggestionDto
{
    /// <summary>Nome do item sugerido.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Vezes que este item foi comprado anteriormente.</summary>
    public int TimesBought { get; set; }

    /// <summary>Data da última compra.</summary>
    public DateTime LastBoughtAt { get; set; }

    /// <summary>Dias desde a última compra.</summary>
    public int DaysSinceLastBought { get; set; }

    /// <summary>Último preço registrado (nulo se nunca teve preço).</summary>
    public decimal? EstimatedPrice { get; set; }

    /// <summary>Última unidade de medida registrada.</summary>
    public string Unit { get; set; } = "un";
}
