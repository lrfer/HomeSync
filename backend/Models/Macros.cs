namespace HomeSync.Api.Models;

/// <summary>
/// Macronutrientes por 100g ou 100ml de um ingrediente.
/// </summary>
public class Macros
{
    public double Calories { get; set; }
    public double Carbs { get; set; }
    public double Proteins { get; set; }
    public double Fats { get; set; }
    public double Fiber { get; set; }
    public double Sodium { get; set; } // em mg
}
