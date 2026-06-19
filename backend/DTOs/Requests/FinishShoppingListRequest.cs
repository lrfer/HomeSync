using System.Collections.Generic;

namespace HomeSync.Api.DTOs.Requests;

public class FinishShoppingListRequest
{
    public string ListName { get; set; } = "Geral";
    public List<string> CheckedIds { get; set; } = new();
}
