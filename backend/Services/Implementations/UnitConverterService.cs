using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace HomeSync.Api.Services;

public class UnitConverterService : IUnitConverterService
{
    private static readonly HashSet<string> CulinaryUnits = new(StringComparer.OrdinalIgnoreCase)
    {
        "xícara", "xícaras", "xicara", "xicaras", "cup", "cups",
        "colher de sopa", "colheres de sopa", "colher de sopa (sopa)", "colher sopa", "colheres sopa", "tbsp",
        "colher de chá", "colheres de chá", "colher chá", "colheres chá", "tsp",
        "colher de sobremesa", "colheres de sobremesa",
        "copo", "copos"
    };

    // R21-B6: GetCleanIngredientName roda RemoveDiacritics ANTES do lookup — chaves ACENTUADAS
    // ("açúcar", "óleo", "água", "chocolate em pó", "fermento em pó") eram inalcançáveis (código
    // morto). Mantidas só as versões sem acento (para as quais a normalização converge).
    private static readonly Dictionary<string, string> ExactIngredientMappings = new(StringComparer.OrdinalIgnoreCase)
    {
        { "farinha", "farinha" },
        { "farinha de trigo", "farinha" },
        { "acucar", "acucar" },
        { "manteiga", "manteiga" },
        { "margarina", "margarina" },
        { "oleo", "oleo" },
        { "oleo de soja", "oleo" },
        { "leite", "leite" },
        { "leite integral", "leite" },
        { "agua", "agua" },
        { "ovo", "ovo" },
        { "ovos", "ovo" },
        { "cacau", "cacau" },
        { "chocolate em po", "chocolate em po" },
        { "sal", "sal" },
        { "fermento", "fermento" },
        { "fermento em po", "fermento" }
    };
    private readonly Dictionary<string, double> _standardFactors = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, (double CupGrams, double TbspGrams)> _densityMap = new(StringComparer.OrdinalIgnoreCase);
    private readonly ILogger<UnitConverterService>? _logger;

    public class DensityConfig
    {
        public Dictionary<string, double>? StandardFactors { get; set; }
        public Dictionary<string, DensityValues>? DensityMap { get; set; }
    }

    public class DensityValues
    {
        public double CupGrams { get; set; }
        public double TbspGrams { get; set; }
    }

    private static readonly Dictionary<string, double> DefaultStandardFactors = new(StringComparer.OrdinalIgnoreCase)
    {
        // Direct volume conversion to ml
        { "xícara", 240 },
        { "xícaras", 240 },
        { "xicara", 240 },
        { "xicaras", 240 },
        { "colher de sopa", 15 },
        { "colheres de sopa", 15 },
        { "colher de sopa (sopa)", 15 },
        { "colher sopa", 15 },
        { "colheres sopa", 15 },
        { "colher de chá", 5 },
        { "colheres de chá", 5 },
        { "colher chá", 5 },
        { "colheres chá", 5 },
        { "colher de sobremesa", 10 },
        { "colheres de sobremesa", 10 },
        { "copo", 200 },
        { "copos", 200 },
        { "dente", 5 }, // 1 dente de alho = ~5g
        { "dentes", 5 },
        { "unidade", 1 },
        { "unidades", 1 },
        { "un", 1 },
        { "g", 1 },
        { "kg", 1000 },
        { "ml", 1 },
        { "l", 1000 },
        { "litro", 1000 },
        { "litros", 1000 }
    };

    private static readonly Dictionary<string, (double CupGrams, double TbspGrams)> DefaultDensityMap = new(StringComparer.OrdinalIgnoreCase)
    {
        // "farinha de trigo" removido: GetCleanIngredientName já normaliza para "farinha" antes do
        // lookup de densidade — a chave nunca era atingida (R21-B6).
        { "farinha", (120, 7.5) },
        { "acucar", (200, 12.5) },
        { "manteiga", (225, 14) },
        { "margarina", (225, 14) },
        { "oleo", (200, 12.5) },
        { "leite", (245, 15) },
        { "agua", (240, 15) },
        { "ovo", (50, 50) },
        { "ovos", (50, 50) },
        { "cacau", (100, 6) },
        { "chocolate em po", (100, 6) },
        { "sal", (300, 18) },
        { "fermento", (150, 10) }
    };

    public UnitConverterService(IOptions<DensityConfig> options, ILogger<UnitConverterService>? logger = null)
    {
        _logger = logger;
        // Carrega os fallbacks estáticos primeiro
        foreach (var kv in DefaultStandardFactors)
        {
            _standardFactors[kv.Key] = kv.Value;
        }
        foreach (var kv in DefaultDensityMap)
        {
            _densityMap[kv.Key] = kv.Value;
        }

        var config = options.Value;
        if (config != null)
        {
            if (config.StandardFactors != null)
            {
                foreach (var kv in config.StandardFactors)
                {
                    _standardFactors[kv.Key] = kv.Value;
                }
            }
            if (config.DensityMap != null)
            {
                foreach (var kv in config.DensityMap)
                {
                    _densityMap[kv.Key] = (kv.Value.CupGrams, kv.Value.TbspGrams);
                }
            }
        }
    }

    public double Convert(string ingredientName, double quantity, string fromUnit, string toUnit)
    {
        fromUnit = fromUnit.Trim().ToLowerInvariant();
        toUnit = toUnit.Trim().ToLowerInvariant();

        if (fromUnit == toUnit)
        {
            return quantity;
        }

        // Direct mass-to-mass or volume-to-volume calculations
        double fromFactor = GetStandardFactor(fromUnit);
        double toFactor = GetStandardFactor(toUnit);

        // Normalize units to metric base if possible
        bool isFromMetric = fromUnit is "g" or "kg" or "ml" or "l" or "litro" or "litros";
        bool isToMetric = toUnit is "g" or "kg" or "ml" or "l" or "litro" or "litros";

        if (isFromMetric && isToMetric)
        {
            return quantity * (fromFactor / toFactor);
        }

        // Find ingredient density info
        var cleanName = GetCleanIngredientName(ingredientName);
        _densityMap.TryGetValue(cleanName, out var density);

        // If converting from a cup/tbsp culinary unit to metric (g or ml)
        if (IsCulinaryUnit(fromUnit) && isToMetric)
        {
            double densityGrams = GetCulinaryVolumeInGrams(fromUnit, density);
            double metricValue = densityGrams > 0 ? quantity * densityGrams : quantity * fromFactor;

            // Target is kg or l
            if (toUnit is "kg" or "l" or "litro" or "litros")
            {
                return metricValue / 1000.0;
            }
            return metricValue;
        }

        // If converting from metric to culinary unit
        if (isFromMetric && IsCulinaryUnit(toUnit))
        {
            double gramsValue = quantity * fromFactor; // Value in grams/ml
            double densityGrams = GetCulinaryVolumeInGrams(toUnit, density);
            if (densityGrams > 0)
            {
                return gramsValue / densityGrams;
            }
        }

        // Final fallback: standard direct multiplier logic
        return quantity * (fromFactor / toFactor);
    }

    private double GetStandardFactor(string unit)
    {
        if (_standardFactors.TryGetValue(unit, out double factor))
        {
            return factor;
        }
        return 1.0;
    }

    private double GetCulinaryVolumeInGrams(string unit, (double CupGrams, double TbspGrams) density)
    {
        if (unit.Contains("xícara") || unit.Contains("xicara") || unit == "cup" || unit == "cups")
            return density.CupGrams > 0 ? density.CupGrams : 200;
        // R21-B5: copo (200ml) e colher de sobremesa (10ml) estavam em CulinaryUnits mas caíam no
        // `return 0` → a conversão ignorava a densidade (tratava ml como grama). Derivamos da
        // densidade da xícara (240ml) / colher de sopa (15ml).
        if (unit.Contains("copo"))
            return density.CupGrams > 0 ? density.CupGrams * (200.0 / 240.0) : 200;
        if (unit.Contains("sobremesa"))
            return density.TbspGrams > 0 ? density.TbspGrams * (10.0 / 15.0) : 10;
        if (unit.Contains("sopa") || unit == "tbsp")
            return density.TbspGrams > 0 ? density.TbspGrams : 12;
        if (unit.Contains("chá") || unit == "tsp")
            return density.TbspGrams > 0 ? density.TbspGrams / 3.0 : 4;

        return 0;
    }

    private static bool IsCulinaryUnit(string unit)
    {
        return CulinaryUnits.Contains(unit);
    }

    private static string RemoveDiacritics(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;
        var normalizedString = text.Normalize(System.Text.NormalizationForm.FormD);
        var stringBuilder = new System.Text.StringBuilder();

        foreach (var c in normalizedString)
        {
            var unicodeCategory = System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c);
            if (unicodeCategory != System.Globalization.UnicodeCategory.NonSpacingMark)
            {
                stringBuilder.Append(c);
            }
        }

        return stringBuilder.ToString().Normalize(System.Text.NormalizationForm.FormC);
    }

    private static string GetCleanIngredientName(string name)
    {
        name = RemoveDiacritics(name.ToLowerInvariant().Trim());
        
        if (ExactIngredientMappings.TryGetValue(name, out var mapped))
        {
            return mapped;
        }
        
        // Safe regex fallbacks for word boundaries (e.g., "farinha integral", "acucar mascavo")
        if (System.Text.RegularExpressions.Regex.IsMatch(name, @"\bfarinha\b")) return "farinha";
        if (System.Text.RegularExpressions.Regex.IsMatch(name, @"\bacucar\b")) return "acucar";
        if (System.Text.RegularExpressions.Regex.IsMatch(name, @"\bmanteiga\b")) return "manteiga";
        if (System.Text.RegularExpressions.Regex.IsMatch(name, @"\bmargarina\b")) return "margarina";
        
        return name;
    }
}
