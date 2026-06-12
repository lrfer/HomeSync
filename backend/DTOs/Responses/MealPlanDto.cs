using System;
using System.Collections.Generic;

namespace HomeSync.Api.DTOs.Responses;

/// <summary>
/// Entrada individual em um plano de refeição.
/// </summary>
public class MealPlanEntryDto
{
    /// <summary>
    /// Dia da semana da refeição (0 = Domingo, 1 = Segunda, etc.).
    /// </summary>
    public int DayOfWeek { get; set; }

    /// <summary>
    /// Tipo de refeição (ex: Café da Manhã, Almoço, Jantar, Lanche).
    /// </summary>
    public string MealType { get; set; } = string.Empty;

    /// <summary>
    /// ID da receita planejada.
    /// </summary>
    public string RecipeId { get; set; } = string.Empty;

    /// <summary>
    /// Título ou nome da receita planejada.
    /// </summary>
    public string RecipeTitle { get; set; } = string.Empty;

    /// <summary>
    /// Quantidade de porções planejadas.
    /// </summary>
    public int Servings { get; set; } = 1;
}

/// <summary>
/// DTO de plano de refeições semanal.
/// </summary>
public class MealPlanDto
{
    /// <summary>
    /// ID do plano de refeições.
    /// </summary>
    public string? Id { get; set; }

    /// <summary>
    /// Data de início da semana correspondente (geralmente a segunda-feira).
    /// </summary>
    public DateTime WeekStartDate { get; set; }

    /// <summary>
    /// Lista de refeições planejadas para a semana.
    /// </summary>
    public List<MealPlanEntryDto> Entries { get; set; } = new();

    /// <summary>
    /// ID do perfil de usuário associado.
    /// </summary>
    public string? ProfileId { get; set; }
}

