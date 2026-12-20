namespace HomeSync.Api.DTOs.Responses;

/// <summary>Série planejada. Use <c>Reps</c> OU a faixa <c>RepRangeStart</c>–<c>RepRangeEnd</c>.</summary>
public class WorkoutSetDto
{
    /// <summary>normal | warmup | dropset | failure.</summary>
    public string Type { get; set; } = "normal";
    public int? Reps { get; set; }
    public int? RepRangeStart { get; set; }
    public int? RepRangeEnd { get; set; }
    public double? WeightKg { get; set; }
    public int? DurationSeconds { get; set; }
    public int? DistanceMeters { get; set; }
}

/// <summary>Exercício de uma rotina (a ordem é a posição na lista).</summary>
public class RoutineExerciseDto
{
    public string Name { get; set; } = string.Empty;
    public string MuscleGroup { get; set; } = "other";
    public int? RestSeconds { get; set; }
    public string? Notes { get; set; }
    public int? SupersetId { get; set; }
    public List<WorkoutSetDto> Sets { get; set; } = new();
}

/// <summary>Um dia da divisão (ex.: Push, Treino A).</summary>
public class WorkoutRoutineDto
{
    /// <summary>Id estável dentro da divisão; vazio numa rotina nova (o servidor gera).</summary>
    public string? Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Notes { get; set; }
    public List<RoutineExerciseDto> Exercises { get; set; } = new();
}

/// <summary>Divisão de treino: nome, posição na lista e rotinas em ordem.</summary>
public class WorkoutSplitDto
{
    public string? Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Notes { get; set; }
    /// <summary>Somente leitura: a ordem muda por <c>PUT /workouts/splits/order</c>.</summary>
    public int Position { get; set; }
    public List<WorkoutRoutineDto> Routines { get; set; } = new();
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

/// <summary>Nova ordem das divisões: todos os ids do usuário, do topo para baixo.</summary>
public class ReorderWorkoutSplitsRequest
{
    public List<string> OrderedIds { get; set; } = new();
}
