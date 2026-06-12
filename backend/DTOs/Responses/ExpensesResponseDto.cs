using System.Collections.Generic;

namespace HomeSync.Api.DTOs.Responses;

public class ExpensesResponseDto
{
    public double TotalSpent { get; set; }
    public List<ShoppingItemDto> Items { get; set; } = new();
}
