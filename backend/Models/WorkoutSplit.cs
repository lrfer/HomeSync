namespace HomeSync.Api.Models;

/// <summary>Tipos de série aceitos — os mesmos quatro do modelo de rotinas do Hevy.</summary>
public static class WorkoutSetTypes
{
    public const string Normal = "normal";
    public const string Warmup = "warmup";
    public const string Dropset = "dropset";
    public const string Failure = "failure";

    public static readonly string[] All = { Normal, Warmup, Dropset, Failure };
}

/// <summary>Grupos musculares aceitos (vocabulário fechado para permitir filtro e estatística).</summary>
public static class MuscleGroups
{
    public static readonly string[] All =
    {
        "chest", "upper_back", "lats", "lower_back", "traps", "shoulders", "biceps", "triceps",
        "forearms", "abdominals", "quadriceps", "hamstrings", "glutes", "calves", "abductors",
        "adductors", "neck", "cardio", "full_body", "other"
    };
}

/// <summary>Série planejada de um exercício. Repetição fixa OU faixa (ex.: 8–12).</summary>
public class WorkoutSet
{
    public string Type { get; set; } = WorkoutSetTypes.Normal;
    public int? Reps { get; set; }
    public int? RepRangeStart { get; set; }
    public int? RepRangeEnd { get; set; }
    public double? WeightKg { get; set; }
    public int? DurationSeconds { get; set; }
    public int? DistanceMeters { get; set; }
}

/// <summary>Exercício dentro de uma rotina. A ordem é a posição na lista.</summary>
public class RoutineExercise
{
    public string Name { get; set; } = string.Empty;
    public string MuscleGroup { get; set; } = "other";
    public int? RestSeconds { get; set; }
    public string? Notes { get; set; }

    /// <summary>Exercícios com o mesmo número formam um bi-set/superset; null = isolado.</summary>
    public int? SupersetId { get; set; }

    public List<WorkoutSet> Sets { get; set; } = new();
}

/// <summary>Um "dia" da divisão (ex.: Push, Treino A). A ordem é a posição na lista.</summary>
public class WorkoutRoutine
{
    /// <summary>Id estável dentro da divisão (o front usa como key e para "próximo treino").</summary>
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Notes { get; set; }
    public List<RoutineExercise> Exercises { get; set; } = new();
}

/// <summary>
/// Divisão de treino (equivale à "pasta de rotinas" do Hevy): um nome, uma posição na lista do
/// usuário e as rotinas em ordem. Dado PESSOAL — escopo é o UserId, nunca a casa.
/// </summary>
public class WorkoutSplit : IEntity
{
    public string? Id { get; set; }

    public uint Version { get; set; }

    /// <summary>Escopo pessoal (= UserId), via <c>GetRequiredPersonalScopeId</c>.</summary>
    public string? ProfileId { get; set; }

    public string Title { get; set; } = string.Empty;

    public string? Notes { get; set; }

    /// <summary>Ordem na lista do usuário; 0 = topo. Divisão nova entra no topo.</summary>
    public int Position { get; set; }

    public List<WorkoutRoutine> Routines { get; set; } = new();

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Garante id único para cada rotina: preserva os que vieram, gera para os vazios e troca
    /// duplicados (o cliente pode copiar uma rotina inteira, id incluso).
    /// </summary>
    public void EnsureRoutineIds()
    {
        var seen = new HashSet<string>();
        foreach (var routine in Routines)
        {
            if (string.IsNullOrWhiteSpace(routine.Id) || !seen.Add(routine.Id))
            {
                routine.Id = Guid.NewGuid().ToString("N");
                seen.Add(routine.Id);
            }
        }
    }
}
