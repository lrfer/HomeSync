using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HomeSync.Api.Models.Sqlite;

public class ProdutoComercial
{
    [Key]
    public int Id { get; set; }

    [Required]
    [MaxLength(50)]
    public string Barcode { get; set; } = string.Empty;

    [MaxLength(100)]
    public string Brand { get; set; } = string.Empty;

    [Required]
    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    // Specific macros per 100g/100ml for this product
    public double Calories { get; set; }
    public double Carbs { get; set; }
    public double Proteins { get; set; }
    public double Fats { get; set; }
    public double Fiber { get; set; }
    public double Sodium { get; set; }

    // Backup Ingredient Relationship
    public int? IngredienteBaseId { get; set; }

    [ForeignKey("IngredienteBaseId")]
    public IngredienteBase? IngredienteBase { get; set; }
}
