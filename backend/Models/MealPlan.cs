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
}
