namespace HomeSync.Api.Models;

/// <summary>
/// Item da dispensa do usuário com preço, validade e macros.
/// </summary>
public class PantryItem : IEntity
{
    public string? Id { get; set; }

    public uint Version { get; set; }


    /// <summary>Nome padronizado do ingrediente (ex: "leite condensado").</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Quantidade disponível na unidade base.</summary>
    public double Quantity { get; set; }

    /// <summary>Unidade base: "g", "ml" ou "unidade".</summary>
    public string Unit { get; set; } = "g";

    /// <summary>Preço pago pelo item (em R$), usado para calcular custo de receitas.</summary>
    public decimal? Price { get; set; }

    /// <summary>Data de validade do item (opcional, para alertas de vencimento).</summary>
    public DateTime? ExpirationDate { get; set; }

    /// <summary>Código de barras do produto.</summary>
    public string? Barcode { get; set; }

    /// <summary>Padrões de busca para o mapeamento da nota fiscal (ex: "acai tropical").</summary>
    public List<string> MatchPatterns { get; set; } = new();

    /// <summary>Tipo do item da dispensa: Food, Hygiene, Cleaning, Others.</summary>
    public string Type { get; set; } = "Food";

    /// <summary>Macronutrientes por 100g/100ml deste item.</summary>
    public Macros? MacrosPer100 { get; set; }

    /// <summary>Indica se os macros são genéricos/estimados ou exatos da marca.</summary>
    public bool IsGenericMacros { get; set; }

    /// <summary>Fronteira de INQUILINATO: a casa a que este item pertence. Ver Recipe.ProfileId.</summary>
    public string? ProfileId { get; set; }

    /// <summary>AUTORIA: quem criou. Vira null na exclusão de conta; o item fica com a família.</summary>
    public string? CreatedByUserId { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Reduz a quantidade de forma segura respeitando as regras do domínio.</summary>
    public double DeductQuantity(double quantityUsed)
    {
        if (quantityUsed < 0)
        {
            throw new ArgumentException("error.negativePantryDeduction");
        }
        var deduct = Math.Min(Quantity, quantityUsed);
        Quantity -= deduct;
        UpdatedAt = DateTime.UtcNow;
        return deduct;
    }
}
