using System.ComponentModel.DataAnnotations;

namespace HomeSync.Api.DTOs.Requests;

public class CrowdsourceProductRequest
{
    [Required]
    public string Barcode { get; set; } = string.Empty;

    [Required]
    public string Name { get; set; } = string.Empty;

    [Required]
    public string Brand { get; set; } = string.Empty;

    public double Calories { get; set; }
    public double Carbs { get; set; }
    public double Proteins { get; set; }
    public double Fats { get; set; }
    public double Fiber { get; set; }
    public double Sodium { get; set; }
}
