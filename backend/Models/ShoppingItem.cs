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
    public string? ProfileId { get; set; }
    public string ListName { get; set; } = "Geral";
    public DateTime? CheckedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public void ToggleChecked(bool isChecked)
    {
        IsChecked = isChecked;
        CheckedAt = isChecked ? DateTime.UtcNow : null;
    }
}
