using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace HomeSync.Api.Models;

/// <summary>
/// Documento principal de receita no MongoDB.
/// </summary>
public class Recipe : IDocument
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string? Id { get; set; }

    public int Version { get; set; }


    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;

    /// <summary>Categoria principal: "Sobremesa", "Prato Principal", "Entrada", etc.</summary>
    public string Category { get; set; } = string.Empty;

    /// <summary>Tags flexíveis: ["Gelado", "Torta", "Fácil", "Sem Glúten"].</summary>
    public List<string> Tags { get; set; } = new();

    /// <summary>Lista estruturada de ingredientes com macros e substituições.</summary>
    public List<Ingredient> Ingredients { get; set; } = new();

    /// <summary>Macronutrientes gerais da receita inteira ou por porção.</summary>
    public Macros? Macros { get; set; }

    /// <summary>Lista ordenada dos passos do preparo.</summary>
    public List<string> Steps { get; set; } = new();

    /// <summary>Timers correspondentes aos passos (em segundos, null para passos sem timer).</summary>
    public List<int?> StepTimers { get; set; } = new();

    /// <summary>Tempo de preparo estimado em minutos.</summary>
    public int PrepTime { get; set; }

    /// <summary>Quantidade de porções padrão que a receita rende.</summary>
    public int Servings { get; set; } = 1;

    /// <summary>URL ou base64 da imagem da receita.</summary>
    public string? ImageUrl { get; set; }

    /// <summary>ID do perfil/usuário dono da receita.</summary>
    public string? ProfileId { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public void RecalculateMacrosFromIngredients()
    {
        var total = new Macros();
        foreach (var ing in Ingredients)
        {
            if (ing.MacrosPer100 != null)
            {
                var factor = ing.Quantity / 100.0;
                total.Calories += ing.MacrosPer100.Calories * factor;
                total.Proteins += ing.MacrosPer100.Proteins * factor;
                total.Carbs += ing.MacrosPer100.Carbs * factor;
                total.Fats += ing.MacrosPer100.Fats * factor;
            }
        }
        Macros = total;
        UpdatedAt = DateTime.UtcNow;
    }
}
