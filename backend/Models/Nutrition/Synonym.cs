using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HomeSync.Api.Models.Nutrition;

public class Synonym
{
    [Key]
    public int Id { get; set; }

    [Required]
    [MaxLength(200)]
    public string Term { get; set; } = string.Empty;

    [Required]
    public int BaseIngredientId { get; set; }

    [ForeignKey("BaseIngredientId")]
    public BaseIngredient? BaseIngredient { get; set; }
}
