using System.Collections.Generic;

namespace HomeSync.Api.DTOs.Responses;

/// <summary>
/// Item extraído de uma nota fiscal (NFC-e).
/// </summary>
public class NfceItem
{
    /// <summary>
    /// Nome do item extraído.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Quantidade adquirida.
    /// </summary>
    public double Quantity { get; set; }

    /// <summary>
    /// Unidade de medida (ex: UN, KG, G).
    /// </summary>
    public string Unit { get; set; } = "g";

    /// <summary>
    /// Preço pago pelo item.
    /// </summary>
    public decimal Price { get; set; }

    /// <summary>
    /// Tags ou categorias inferidas para o item.
    /// </summary>
    public List<string> Tags { get; set; } = new();

    /// <summary>
    /// Sinaliza se o item necessita de revisão manual pelo usuário.
    /// </summary>
    public bool RequiresManualReview { get; set; }
}

/// <summary>
/// Resposta de processamento OCR para itens de despensa.
/// </summary>
public class PantryOcrResponse
{
    /// <summary>
    /// Nome detectado do produto.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Código de barras detectado (se houver).
    /// </summary>
    public string? Barcode { get; set; }

    /// <summary>
    /// Unidade de medida detectada ou inferida.
    /// </summary>
    public string Unit { get; set; } = "g";

    /// <summary>
    /// Padrões de texto recomendados para correspondência e busca.
    /// </summary>
    public List<string> MatchPatterns { get; set; } = new();

    /// <summary>
    /// Tamanho da porção de referência declarada na embalagem (g ou ml). Default 100.
    /// </summary>
    public double PortionSize { get; set; } = 100;

    /// <summary>
    /// Macronutrientes extraídos da tabela nutricional da imagem (normalizados para 100g/ml pelo backend).
    /// </summary>
    public OcrMacros Macros { get; set; } = new();
}

/// <summary>
/// Macronutrientes extraídos via OCR.
/// </summary>
public class OcrMacros
{
    public double Calories { get; set; }
    public double Carbs { get; set; }
    public double Protein { get; set; }
    public double Fat { get; set; }
}

/// <summary>
/// Resposta do OCR de tabela nutricional para entrada no diário de dieta.
/// </summary>
public class NutritionOcrResponse
{
    /// <summary>Nome do alimento detectado.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Unidade de medida ('g' ou 'ml').</summary>
    public string Unit { get; set; } = "g";

    /// <summary>
    /// Tamanho da porção de referência declarada na embalagem (g ou ml). Default 100.
    /// </summary>
    public double PortionSize { get; set; } = 100;

    /// <summary>Macronutrientes por 100g/ml extraídos da tabela nutricional (normalizados pelo backend).</summary>
    public NutritionOcrMacros Macros { get; set; } = new();
}

/// <summary>
/// Macronutrientes (schema canônico: Proteins/Fats plural) retornados pelo OCR de dieta.
/// </summary>
public class NutritionOcrMacros
{
    public double Calories { get; set; }
    public double Carbs { get; set; }
    public double Proteins { get; set; }
    public double Fats { get; set; }
}

