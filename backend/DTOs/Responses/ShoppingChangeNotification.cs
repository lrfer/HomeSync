namespace HomeSync.Api.DTOs.Responses;

/// <summary>
/// Detalhe do evento realtime <c>ShoppingUpdated</c>. Antes o broadcast era um sinal seco e o
/// cliente só sabia "algo mudou" — recarregava tudo e não tinha como distinguir um item que
/// SUMIU (finalizado por outro comprador) de um item que nunca existiu. É esse detalhe que
/// sustenta os fantasmas (D8) e o "finalizado por X".
/// </summary>
public class ShoppingChangeNotification
{
    /// <summary>created | updated | deleted | cleared | finished | tags.</summary>
    public string Action { get; set; } = "updated";

    /// <summary>Item afetado, quando a mudança é de um item só.</summary>
    public string? ItemId { get; set; }

    /// <summary>Quem causou a mudança — o próprio autor ignora o eco do seu evento.</summary>
    public string? UserId { get; set; }

    public string? UserName { get; set; }

    /// <summary>Escopo finalizado, nas ações de finalização.</summary>
    public string? ScopeTagId { get; set; }
}
