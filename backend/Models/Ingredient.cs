namespace HomeSync.Api.Models;

/// <summary>
/// Ingrediente estruturado com quantidade padronizada e macros opcionais.
/// </summary>
public class Ingredient
{
    /// <summary>Nome padronizado em minúsculas (ex: "leite condensado").</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Quantidade na unidade base (g, ml ou unidade).</summary>
    public double Quantity { get; set; }

    /// <summary>Unidade base padronizada: "g", "ml" ou "unidade".</summary>
    public string Unit { get; set; } = "g";

    /// <summary>Macronutrientes por 100g/100ml deste ingrediente (opcional).</summary>
    public Macros? MacrosPer100 { get; set; }

    /// <summary>Lista de ingredientes alternativos que podem substituir este.</summary>
    public List<AlternativeIngredient> Alternatives { get; set; } = new();
}

/// <summary>
/// Ingrediente alternativo (substituição) com quantidade equivalente.
/// </summary>
public class AlternativeIngredient
{
    /// <summary>
    /// Nome do ingrediente alternativo.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Quantidade equivalente para substituição.
    /// </summary>
    public double Quantity { get; set; }

    /// <summary>
    /// Unidade de medida do ingrediente alternativo (ex: g, ml, un).
    /// </summary>
    public string Unit { get; set; } = "g";

    /// <summary>
    /// Macronutrientes por 100g/100ml deste ingrediente alternativo (opcional).
    /// </summary>
    public Macros? MacrosPer100 { get; set; }
}

