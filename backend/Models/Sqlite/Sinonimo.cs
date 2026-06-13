using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HomeSync.Api.Models.Sqlite;

public class Sinonimo
{
    [Key]
    public int Id { get; set; }

    [Required]
    [MaxLength(200)]
    public string Termo { get; set; } = string.Empty;

    [Required]
    public int IngredienteBaseId { get; set; }

    [ForeignKey("IngredienteBaseId")]
    public IngredienteBase? IngredienteBase { get; set; }
}
