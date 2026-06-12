namespace HomeSync.Api.DTOs.Responses;

/// <summary>
/// DTO representando uma previsão de itens recomendados para compra.
/// </summary>
public class ShoppingListPredictionDto
{
    /// <summary>
    /// Nome do item previsto.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Quantidade recomendada a ser comprada (Diferença necessária).
    /// </summary>
    public double Needed { get; set; }

    /// <summary>
    /// Unidade de medida (ex: g, ml, un).
    /// </summary>
    public string Unit { get; set; } = string.Empty;

    /// <summary>
    /// Quantidade total requerida para as receitas planejadas.
    /// </summary>
    public double Required { get; set; }

    /// <summary>
    /// Quantidade atual em estoque na despensa.
    /// </summary>
    public double InStock { get; set; }

    /// <summary>
    /// Custo estimado da compra deste item (baseado em preços anteriores).
    /// </summary>
    public double EstimatedCost { get; set; }
}

