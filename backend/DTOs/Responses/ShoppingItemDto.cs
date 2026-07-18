using System;
using System.Collections.Generic;

namespace HomeSync.Api.DTOs.Responses;

/// <summary>
/// DTO representando um item na lista de compras.
/// </summary>
public class ShoppingItemDto
{
    /// <summary>
    /// ID exclusivo do item da lista de compras.
    /// </summary>
    public string? Id { get; set; }

    /// <summary>
    /// Nome do item a ser comprado.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Quantidade necessária do item.
    /// </summary>
    public double Quantity { get; set; }

    /// <summary>
    /// Unidade de medida (ex: g, ml, un, kg).
    /// </summary>
    public string Unit { get; set; } = "g";

    /// <summary>
    /// Preço estimado ou pago pelo item (opcional).
    /// </summary>
    public decimal? Price { get; set; }

    /// <summary>
    /// Define se o item já foi marcado/comprado.
    /// </summary>
    public bool IsChecked { get; set; }

    /// <summary>
    /// Tags associadas ao item (ex: Supermercado, Feira).
    /// </summary>
    public List<string> Tags { get; set; } = new();

    /// <summary>
    /// ID do perfil de usuário associado.
    /// </summary>
    public string? ProfileId { get; set; }

    /// <summary>
    /// Nome da lista à qual o item pertence (ex: Geral, Fim de Semana).
    /// </summary>
    public string ListName { get; set; } = "Geral";

    /// <summary>
    /// Caminho único do item na árvore de tags (subtag, ou principal quando não há subtag).
    /// Sucessor de <see cref="ListName"/>/<see cref="Tags"/>.
    /// </summary>
    public string? TagId { get; set; }

    /// <summary>
    /// Caminho de tags digitado no cadastro ("mercado/carne"). Só de ENTRADA: o backend resolve
    /// para <see cref="TagId"/>, criando os níveis que faltarem, e nunca devolve valor aqui.
    /// </summary>
    public string? TagPath { get; set; }

    /// <summary>
    /// Data e hora em que o item foi marcado como comprado (opcional).
    /// </summary>
    public DateTime? CheckedAt { get; set; }
}

