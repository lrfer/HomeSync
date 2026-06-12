namespace HomeSync.Api.Models;

/// <summary>
/// Macronutrientes por 100g ou 100ml de um ingrediente.
/// </summary>
public class Macros
{
    /// <summary>
    /// Quantidade de calorias (kcal).
    /// </summary>
    public double Calories { get; set; }

    /// <summary>
    /// Quantidade de carboidratos (g).
    /// </summary>
    public double Carbs { get; set; }

    /// <summary>
    /// Quantidade de proteínas (g).
    /// </summary>
    public double Proteins { get; set; }

    /// <summary>
    /// Quantidade de gorduras/lipídios (g).
    /// </summary>
    public double Fats { get; set; }

    /// <summary>
    /// Quantidade de fibras alimentares (g).
    /// </summary>
    public double Fiber { get; set; }

    /// <summary>
    /// Quantidade de sódio (mg).
    /// </summary>
    public double Sodium { get; set; } // em mg
}

