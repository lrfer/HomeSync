using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace HomeSync.Api.Models;

/// <summary>
/// Planejamento semanal de refeições.
/// </summary>
public class MealPlanEntry
{
    /// <summary>Dia da semana: 0 = Domingo, 1 = Segunda, ..., 6 = Sábado.</summary>
    public int DayOfWeek { get; set; }

    /// <summary>Tipo de refeição: "Café da Manhã", "Almoço", "Lanche", "Jantar".</summary>
    public string MealType { get; set; } = string.Empty;

    /// <summary>ID da receita planejada.</summary>
    public string RecipeId { get; set; } = string.Empty;

    /// <summary>Título da receita (cópia para exibição rápida).</summary>
    public string RecipeTitle { get; set; } = string.Empty;

    /// <summary>Quantidade de porções planejadas.</summary>
    public int Servings { get; set; } = 1;
}

/// <summary>
/// Plano semanal com data de início e entradas.
/// </summary>
public class MealPlan : IDocument
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string? Id { get; set; }

    public int Version { get; set; }


    /// <summary>Data de início da semana planejada (segunda-feira).</summary>
    public DateTime WeekStartDate { get; set; }

    /// <summary>Lista de refeições planejadas para a semana.</summary>
    public List<MealPlanEntry> Entries { get; set; } = new();

    /// <summary>ID do perfil/usuário.</summary>
    public string? ProfileId { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public void AddOrUpdateEntry(int dayOfWeek, string mealType, string recipeId, string recipeTitle, int servings)
    {
        if (dayOfWeek < 0 || dayOfWeek > 6)
        {
            throw new ArgumentOutOfRangeException(nameof(dayOfWeek), "Dia da semana deve ser entre 0 e 6.");
        }
        if (servings <= 0)
        {
            throw new ArgumentException("A quantidade de porções deve ser maior que zero.", nameof(servings));
        }

        var existing = Entries.FirstOrDefault(e => e.DayOfWeek == dayOfWeek && e.MealType == mealType);
        if (existing != null)
        {
            existing.RecipeId = recipeId;
            existing.RecipeTitle = recipeTitle;
            existing.Servings = servings;
        }
        else
        {
            Entries.Add(new MealPlanEntry
            {
                DayOfWeek = dayOfWeek,
                MealType = mealType,
                RecipeId = recipeId,
                RecipeTitle = recipeTitle,
                Servings = servings
            });
        }
    }

    public void RemoveEntry(int dayOfWeek, string mealType)
    {
        Entries.RemoveAll(e => e.DayOfWeek == dayOfWeek && e.MealType == mealType);
    }
}
