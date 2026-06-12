using System.Collections.Generic;

namespace HomeSync.Api.DTOs.Responses;

public class NfceItem
{
    public string Name { get; set; } = string.Empty;
    public double Quantity { get; set; }
    public string Unit { get; set; } = "g";
    public double Price { get; set; }
    public List<string> Tags { get; set; } = new();
}

public class PantryOcrResponse
{
    public string Name { get; set; } = string.Empty;
    public string? Barcode { get; set; }
    public string Unit { get; set; } = "g";
    public List<string> MatchPatterns { get; set; } = new();
    public OcrMacros Macros { get; set; } = new();
}

public class OcrMacros
{
    public double Calories { get; set; }
    public double Carbs { get; set; }
    public double Protein { get; set; }
    public double Fat { get; set; }
}
