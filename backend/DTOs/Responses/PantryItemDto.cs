using System;
using System.Collections.Generic;
using HomeSync.Api.Models;

namespace HomeSync.Api.DTOs.Responses;

public class PantryItemDto
{
    public string? Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public double Quantity { get; set; }
    public string Unit { get; set; } = "g";
    public double? Price { get; set; }
    public DateTime? ExpirationDate { get; set; }
    public string? Barcode { get; set; }
    public List<string> MatchPatterns { get; set; } = new();
    public string Type { get; set; } = "Food";
    public Macros? MacrosPer100 { get; set; }
    public string? ProfileId { get; set; }
}
