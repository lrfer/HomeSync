namespace HomeSync.Api.DTOs.Responses;

public class ProductNutritionDto
{
    public string Name { get; set; } = string.Empty;
    public string Brand { get; set; } = string.Empty;
    public string? Barcode { get; set; }
    
    /// <summary> Calorias reportadas por fração base de 100g (sólido) ou 100ml (líquido) </summary>
    public double Calories { get; set; }
    
    /// <summary> Carboidratos reportados por fração base de 100g (sólido) ou 100ml (líquido) </summary>
    public double Carbs { get; set; }
    
    /// <summary> Proteínas reportadas por fração base de 100g (sólido) ou 100ml (líquido) </summary>
    public double Proteins { get; set; }
    
    /// <summary> Gorduras reportadas por fração base de 100g (sólido) ou 100ml (líquido) </summary>
    public double Fats { get; set; }
    
    /// <summary> Fibras reportadas por fração base de 100g (sólido) ou 100ml (líquido) </summary>
    public double Fiber { get; set; }
    
    /// <summary> Sódio reportado **puramente em miligramas (mg)** por base de 100g ou 100ml </summary>
    public double Sodium { get; set; }
    
    public string Source { get; set; } = string.Empty; // LocalCatalog, OpenFoodFacts, GlobalPostgres, GenericFallback
    public bool IsGeneric { get; set; }
}
