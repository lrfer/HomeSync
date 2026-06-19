using System.ComponentModel.DataAnnotations;

namespace HomeSync.Api.Models.Nutrition;

public class BaseIngredient
{
    [Key]
    public int Id { get; set; }

    [Required]
    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    // Macros per 100g or 100ml
    public double Calories { get; set; }
    public double Carbs { get; set; }
    public double Proteins { get; set; }
    public double Fats { get; set; }
    public double Fiber { get; set; }
    public double Sodium { get; set; }

    // Popularity and defaults
    public int UsageFrequency { get; set; } = 0;

    [Required]
    [MaxLength(50)]
    public string DefaultUnit { get; set; } = "g";

    // Relationships
    public ICollection<CommercialProduct> CommercialProducts { get; set; } = new List<CommercialProduct>();
    public ICollection<Synonym> Synonyms { get; set; } = new List<Synonym>();
}
