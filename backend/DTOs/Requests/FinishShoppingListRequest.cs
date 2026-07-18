using System.Collections.Generic;

namespace HomeSync.Api.DTOs.Requests;

public class FinishShoppingListRequest
{
    /// <summary>
    /// Escopo da compra (tag principal ou subtag). Nulo = lista inteira do perfil.
    /// Sucessor de <c>ListName</c>: a tag principal É a lista (D1).
    /// </summary>
    public string? ScopeTagId { get; set; }

    public List<string> CheckedIds { get; set; } = new();

    /// <summary>
    /// D7: por padrão o não-marcado PERMANECE na lista. Só é apagado quando o usuário escolhe
    /// "Remover" no modal de finalização.
    /// </summary>
    public bool RemoveUnchecked { get; set; }
}
