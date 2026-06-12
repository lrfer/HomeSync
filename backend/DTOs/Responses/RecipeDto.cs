using System.Collections.Generic;
using HomeSync.Api.Models;

namespace HomeSync.Api.DTOs.Responses;

public class RecipeDto
{
    public string? Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public List<string> Tags { get; set; } = new();
    public List<Ingredient> Ingredients { get; set; } = new();
    public Macros? Macros { get; set; }
    public List<string> Steps { get; set; } = new();
    public List<int?> StepTimers { get; set; } = new();
    public int PrepTime { get; set; }
    public int Servings { get; set; } = 1;
    public string? ImageUrl { get; set; }
    public string? ProfileId { get; set; }
}
