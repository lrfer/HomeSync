namespace HomeSync.Api.Models;

public class ShoppingItem : IEntity
{
    public string? Id { get; set; }

    public uint Version { get; set; }


    public string Name { get; set; } = string.Empty;
    public double Quantity { get; set; }
    public string Unit { get; set; } = "g";
    public decimal? Price { get; set; }
    public bool IsChecked { get; set; }
    public List<string> Tags { get; set; } = new();

    /// <summary>Fronteira de INQUILINATO: a casa a que este item pertence. Ver Recipe.ProfileId.</summary>
    public string? ProfileId { get; set; }

    /// <summary>AUTORIA: quem criou. Vira null na exclusão de conta; o item fica com a família.</summary>
    public string? CreatedByUserId { get; set; }

    public string ListName { get; set; } = "Geral";

    /// <summary>
    /// Caminho ÚNICO do item na árvore de tags (D3): aponta para a subtag, ou para a principal
    /// quando não há subtag. Substitui o par <see cref="ListName"/>/<see cref="Tags"/>, mantidos
    /// por ora só para rollback seguro da migração <c>TagsTwoLevels</c>.
    /// </summary>
    public string? TagId { get; set; }
    public DateTime? CheckedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public void ToggleChecked(bool isChecked)
    {
        IsChecked = isChecked;
        CheckedAt = isChecked ? DateTime.UtcNow : null;
    }
}
