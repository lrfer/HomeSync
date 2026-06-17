using System.Collections.Generic;
using HomeSync.Api.Models;

namespace HomeSync.Api.DTOs.Responses;

/// <summary>
/// DTO representando uma receita culinária.
/// </summary>
public class RecipeDto
{
    /// <summary>
    /// ID exclusivo da receita.
    /// </summary>
    public string? Id { get; set; }

    /// <summary>
    /// Título ou nome da receita.
    /// </summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>
    /// Descrição breve da receita.
    /// </summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>
    /// Categoria da receita (ex: Sobremesa, Almoço, Entrada).
    /// </summary>
    public string Category { get; set; } = string.Empty;

    /// <summary>
    /// Tags associadas (ex: Sem Glúten, Vegano, Rápido).
    /// </summary>
    public List<string> Tags { get; set; } = new();

    /// <summary>
    /// Lista de ingredientes necessários para a receita.
    /// </summary>
    public List<Ingredient> Ingredients { get; set; } = new();

    /// <summary>
    /// Macronutrientes totais calculados para a receita.
    /// </summary>
    public Macros? Macros { get; set; }

    /// <summary>
    /// Passos de preparação (modo de preparo).
    /// </summary>
    public List<string> Steps { get; set; } = new();

    /// <summary>
    /// Tempo de timer associado a cada passo em minutos (opcional).
    /// </summary>
    public List<int?> StepTimers { get; set; } = new();

    /// <summary>
    /// Tempo total de preparação em minutos.
    /// </summary>
    public int PrepTime { get; set; }

    /// <summary>
    /// Quantidade de porções que a receita rende.
    /// </summary>
    public int Servings { get; set; } = 1;

    /// <summary>
    /// URL da imagem ilustrativa da receita (opcional).
    /// </summary>
    public string? ImageUrl { get; set; }

    /// <summary>
    /// ID do perfil de usuário associado.
    /// </summary>
    public string? ProfileId { get; set; }

    /// <summary>
    /// Percentual de ingredientes disponíveis na dispensa (0–100). Populado apenas em GET /recipes/available.
    /// </summary>
    public double MatchPercentage { get; set; }

    /// <summary>
    /// Número de ingredientes da receita que estão prestes a vencer (≤ 3 dias). Populado apenas em GET /recipes/available.
    /// </summary>
    public int UrgencyScore { get; set; }
}

