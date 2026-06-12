using System;
using System.Collections.Generic;
using HomeSync.Api.Models;

namespace HomeSync.Api.DTOs.Responses;

public class DietLogDto
{
    public string? Id { get; set; }
    public DateTime Date { get; set; }
    public List<DietEntry> Entries { get; set; } = new();
    public double? CalorieGoal { get; set; }
    public double? ProteinGoal { get; set; }
    public double? CarbGoal { get; set; }
    public double? FatGoal { get; set; }
    public string? ProfileId { get; set; }
}
