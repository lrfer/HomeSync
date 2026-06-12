using System.ComponentModel.DataAnnotations;

namespace HomeSync.Api.Models.Sqlite;

public class IngredienteBase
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

    // Relationship
    public ICollection<ProdutoComercial> ProdutosComerciais { get; set; } = new List<ProdutoComercial>();
}
