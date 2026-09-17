namespace HomeSync.Api.Models;

/// <summary>
/// Entidade principal de receita.
/// </summary>
public class Recipe : IEntity
{
    public string? Id { get; set; }

    public uint Version { get; set; }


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

    /// <summary>
    /// Fronteira de INQUILINATO: a casa a que esta receita pertence (FamilyId, ou o UserId de quem
    /// ainda não está em família). Não é "o dono pessoa" — ver <see cref="CreatedByUserId"/>.
    /// </summary>
    public string? ProfileId { get; set; }

    /// <summary>
    /// AUTORIA: quem criou. Anulável de propósito — vira null quando a pessoa exclui a conta, e a
    /// receita segue com a família.
    ///
    /// R22: <see cref="ProfileId"/> acumulava os dois papéis ("perfil/usuário dono"), que têm
    /// tempos de vida diferentes: inquilinato precisa ser estável, autoria precisa ser
    /// transferível. Por serem a mesma coluna, não dava para transferir a posse sem mover a
    /// fronteira de segurança — e era isso que fazia receita pré-família sumir na exclusão de
    /// conta. É o mesmo padrão que <c>PurchaseRecord</c> já usava (ProfileId + FinishedByUserId).
    /// </summary>
    public string? CreatedByUserId { get; set; }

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
