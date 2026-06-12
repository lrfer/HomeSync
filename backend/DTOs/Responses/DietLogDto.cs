using System;
using System.Collections.Generic;
using HomeSync.Api.Models;

namespace HomeSync.Api.DTOs.Responses;

/// <summary>
/// DTO representando o registro diário do diário de dieta.
/// </summary>
public class DietLogDto
{
    /// <summary>
    /// ID do registro de diário.
    /// </summary>
    public string? Id { get; set; }

    /// <summary>
    /// Data associada ao diário de dieta.
    /// </summary>
    public DateTime Date { get; set; }

    /// <summary>
    /// Lista de alimentos ou receitas consumidos no dia.
    /// </summary>
    public List<DietEntry> Entries { get; set; } = new();

    /// <summary>
    /// Meta de calorias diária do perfil (kcal, opcional).
    /// </summary>
    public double? CalorieGoal { get; set; }

    /// <summary>
    /// Meta de proteínas diária do perfil (g, opcional).
    /// </summary>
    public double? ProteinGoal { get; set; }

    /// <summary>
    /// Meta de carboidratos diária do perfil (g, opcional).
    /// </summary>
    public double? CarbGoal { get; set; }

    /// <summary>
    /// Meta de gorduras diária do perfil (g, opcional).
    /// </summary>
    public double? FatGoal { get; set; }

    /// <summary>
    /// ID do perfil de usuário associado.
    /// </summary>
    public string? ProfileId { get; set; }
}

