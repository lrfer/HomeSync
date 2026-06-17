namespace HomeSync.Api.DTOs.Responses;

public class ProductNutritionDto
{
    public string Name { get; set; } = string.Empty;
    public string Brand { get; set; } = string.Empty;
    public string? Barcode { get; set; }
    public double Calories { get; set; }
    public double Carbs { get; set; }
    public double Proteins { get; set; }
    public double Fats { get; set; }
    public double Fiber { get; set; }
    public double Sodium { get; set; }
    public string Source { get; set; } = string.Empty; // LocalSqlite, OpenFoodFacts, GlobalProduct, GenericFallback
    public bool IsGeneric { get; set; }
}
