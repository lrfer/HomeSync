using System;
using System.Collections.Generic;
using HomeSync.Api.Models;

namespace HomeSync.Api.DTOs.Responses;

/// <summary>
/// DTO representando um item da despensa.
/// </summary>
public class PantryItemDto
{
    /// <summary>
    /// Identificador único do item.
    /// </summary>
    public string? Id { get; set; }

    /// <summary>
    /// Nome do item.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Quantidade atual em estoque.
    /// </summary>
    public double Quantity { get; set; }

    /// <summary>
    /// Unidade de medida (ex: g, ml, un).
    /// </summary>
    public string Unit { get; set; } = "g";

    /// <summary>
    /// Preço pago pelo item (opcional).
    /// </summary>
    public decimal? Price { get; set; }

    /// <summary>
    /// Data de validade do item (opcional).
    /// </summary>
    public DateTime? ExpirationDate { get; set; }

    /// <summary>
    /// Código de barras do item (opcional).
    /// </summary>
    public string? Barcode { get; set; }

    /// <summary>
    /// Padrões de correspondência de texto para auto-completar.
    /// </summary>
    public List<string> MatchPatterns { get; set; } = new();

    /// <summary>
    /// Tipo do item (ex: Food, Drink, Cleaning, Hygiene).
    /// </summary>
    public string Type { get; set; } = "Food";

    /// <summary>
    /// Informações nutricionais por 100g ou 100ml.
    /// </summary>
    public Macros? MacrosPer100 { get; set; }

    /// <summary>
    /// Indica se os macros são genéricos/estimados ou exatos da marca.
    /// </summary>
    public bool IsGenericMacros { get; set; }

    /// <summary>
    /// ID do perfil de usuário associado.
    /// </summary>
    public string? ProfileId { get; set; }
}

