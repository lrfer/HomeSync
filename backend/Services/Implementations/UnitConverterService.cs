using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;

namespace HomeSync.Api.Services;

public class UnitConverterService
{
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
        { "farinha", (120, 7.5) },
        { "farinha de trigo", (120, 7.5) },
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

    public UnitConverterService(IWebHostEnvironment env, ILogger<UnitConverterService>? logger = null)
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

        // Tenta ler o JSON dinâmico de forma robusta a partir do ContentRootPath
        try
        {
            string[] possiblePaths = new[]
            {
                Path.Combine(env.ContentRootPath, "density_mappings.json"),
                Path.Combine(AppContext.BaseDirectory, "density_mappings.json"),
                Path.Combine(Directory.GetCurrentDirectory(), "density_mappings.json"),
                Path.Combine(Directory.GetCurrentDirectory(), "backend", "density_mappings.json"),
                "density_mappings.json"
            };

            foreach (var path in possiblePaths)
            {
                if (File.Exists(path))
                {
                    var json = File.ReadAllText(path);
                    var config = JsonSerializer.Deserialize<DensityConfig>(json, new JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true
                    });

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
                        break;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, "[UnitConverterService] Erro ao carregar density_mappings.json, mantendo defaults.");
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
            double metricValue = 0;
            if (fromUnit.Contains("xícara") || fromUnit.Contains("xicara") || fromUnit == "cup" || fromUnit == "cups")
            {
                metricValue = quantity * (density.CupGrams > 0 ? density.CupGrams : 200);
            }
            else if (fromUnit.Contains("sopa") || fromUnit == "tbsp")
            {
                metricValue = quantity * (density.TbspGrams > 0 ? density.TbspGrams : 12);
            }
            else if (fromUnit.Contains("chá") || fromUnit == "tsp")
            {
                metricValue = quantity * (density.TbspGrams > 0 ? density.TbspGrams / 3.0 : 4);
            }
            else
            {
                // General fallback via StandardFactors
                metricValue = quantity * fromFactor;
            }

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
            if (toUnit.Contains("xícara") || toUnit.Contains("xicara") || toUnit == "cup" || toUnit == "cups")
            {
                return gramsValue / (density.CupGrams > 0 ? density.CupGrams : 200);
            }
            if (toUnit.Contains("sopa") || toUnit == "tbsp")
            {
                return gramsValue / (density.TbspGrams > 0 ? density.TbspGrams : 12);
            }
            if (toUnit.Contains("chá") || toUnit == "tsp")
            {
                return gramsValue / (density.TbspGrams > 0 ? density.TbspGrams / 3.0 : 4);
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

    private static bool IsCulinaryUnit(string unit)
    {
        return unit.Contains("xícara") || unit.Contains("xicara") || unit.Contains("sopa") || unit.Contains("chá") || 
               unit == "cup" || unit == "cups" || unit == "tbsp" || unit == "tsp" || unit.Contains("sobremesa") || unit.Contains("copo");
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
        // Look for keywords in the normalized name
        if (name.Contains("farinha")) return "farinha";
        if (name.Contains("acucar")) return "acucar";
        if (name.Contains("manteiga")) return "manteiga";
        if (name.Contains("margarina")) return "margarina";
        if (name.Contains("oleo")) return "oleo";
        if (name.Contains("leite")) return "leite";
        if (name.Contains("agua")) return "agua";
        if (name.Contains("ovo")) return "ovo";
        if (name.Contains("cacau")) return "cacau";
        if (name.Contains("chocolate")) return "chocolate em po";
        if (name.Contains("sal")) return "sal";
        if (name.Contains("fermento")) return "fermento";
        return name;
    }
}
