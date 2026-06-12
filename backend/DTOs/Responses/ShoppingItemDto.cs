using System;
using System.Collections.Generic;

namespace HomeSync.Api.DTOs.Responses;

public class ShoppingItemDto
{
    public string? Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public double Quantity { get; set; }
    public string Unit { get; set; } = "g";
    public double? Price { get; set; }
    public bool IsChecked { get; set; }
    public List<string> Tags { get; set; } = new();
    public string? ProfileId { get; set; }
    public string ListName { get; set; } = "Geral";
    public DateTime? CheckedAt { get; set; }
}
