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
    public double Price { get; set; }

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
    /// Macronutrientes extraídos da tabela nutricional da imagem.
    /// </summary>
    public OcrMacros Macros { get; set; } = new();
}

/// <summary>
/// Macronutrientes extraídos via OCR.
/// </summary>
public class OcrMacros
{
    /// <summary>
    /// Quantidade de calorias (kcal).
    /// </summary>
    public double Calories { get; set; }

    /// <summary>
    /// Quantidade de carboidratos (g).
    /// </summary>
    public double Carbs { get; set; }

    /// <summary>
    /// Quantidade de proteínas (g).
    /// </summary>
    public double Protein { get; set; }

    /// <summary>
    /// Quantidade de gorduras (g).
    /// </summary>
    public double Fat { get; set; }
}

