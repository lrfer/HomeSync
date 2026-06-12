using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace HomeSync.Api.Models;

/// <summary>
/// Registro de uma entrada no diário de dieta (pode ser uma receita ou alimento isolado).
/// </summary>
public class DietEntry
{
    /// <summary>Tipo de entrada: "recipe" ou "product".</summary>
    public string EntryType { get; set; } = "product";

    /// <summary>ID da receita (se EntryType == "recipe").</summary>
    public string? RecipeId { get; set; }

    /// <summary>Título da receita ou nome do produto isolado.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Quantidade consumida em gramas/ml ou porções.</summary>
    public double Quantity { get; set; }

    /// <summary>Unidade: "g", "ml", "porção".</summary>
    public string Unit { get; set; } = "g";

    /// <summary>Macros totais calculados para a quantidade consumida.</summary>
    public Macros Macros { get; set; } = new();

    /// <summary>Horário do consumo.</summary>
    public string Time { get; set; } = "08:00";
}

/// <summary>
/// Diário de dieta de um dia específico.
/// </summary>
public class DietLog : IDocument
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string? Id { get; set; }

    public int Version { get; set; }


    /// <summary>Data do registro (apenas data, sem hora).</summary>
    public DateTime Date { get; set; }

    /// <summary>Lista de entradas de consumo ao longo do dia.</summary>
    public List<DietEntry> Entries { get; set; } = new();

    /// <summary>Meta diária de calorias definida pelo usuário.</summary>
    public double? CalorieGoal { get; set; }

    /// <summary>Meta diária de proteínas (g).</summary>
    public double? ProteinGoal { get; set; }

    /// <summary>Meta diária de carboidratos (g).</summary>
    public double? CarbGoal { get; set; }

    /// <summary>Meta diária de gorduras (g).</summary>
    public double? FatGoal { get; set; }

    /// <summary>ID do perfil/usuário.</summary>
    public string? ProfileId { get; set; }

    public void AddEntry(DietEntry entry)
    {
        if (entry.Quantity <= 0)
        {
            throw new ArgumentException("A quantidade consumida deve ser maior que zero.");
        }
        Entries.Add(entry);
    }

    public Macros GetTotalConsumedMacros()
    {
        var total = new Macros();
        foreach (var entry in Entries)
        {
            if (entry.Macros != null)
            {
                total.Calories += entry.Macros.Calories;
                total.Proteins += entry.Macros.Proteins;
                total.Carbs += entry.Macros.Carbs;
                total.Fats += entry.Macros.Fats;
            }
        }
        return total;
    }
}
