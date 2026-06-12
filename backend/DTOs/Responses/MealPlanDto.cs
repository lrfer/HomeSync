using System;
using System.Collections.Generic;

namespace HomeSync.Api.DTOs.Responses;

public class MealPlanEntryDto
{
    public int DayOfWeek { get; set; }
    public string MealType { get; set; } = string.Empty;
    public string RecipeId { get; set; } = string.Empty;
    public string RecipeTitle { get; set; } = string.Empty;
    public int Servings { get; set; } = 1;
}

public class MealPlanDto
{
    public string? Id { get; set; }
    public DateTime WeekStartDate { get; set; }
    public List<MealPlanEntryDto> Entries { get; set; } = new();
    public string? ProfileId { get; set; }
}
