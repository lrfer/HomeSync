using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;

namespace HomeSync.Api.Services;

public class OcrSanitizerService : IOcrSanitizerService
{
    // R19-B1: compiladas uma única vez — antes eram instanciadas a cada item do cupom.
    private static readonly Regex QuantityUnitRegex = new(@"^(.*?)\s+(\d+(?:[\.,]\d+)?)\s*(kg|g|l|ml|un)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex TrailingNumberRegex = new(@"^(.*?)\s+(\d+(?:[\.,]\d+)?)$", RegexOptions.Compiled);

    private readonly IRepository<PantryItem> _pantryRepository;

    // R19-B1: o serviço é Scoped — a despensa do perfil é carregada UMA vez por request,
    // não uma vez por item do cupom (cupom de 30 itens fazia 30 full-loads).
    private readonly Dictionary<string, IReadOnlyList<PantryItem>> _pantryCacheByProfile = new();

    public OcrSanitizerService(IRepository<PantryItem> pantryRepository)
    {
        _pantryRepository = pantryRepository;
    }

    private async Task<IReadOnlyList<PantryItem>> GetPantryItemsAsync(string profileId)
    {
        if (_pantryCacheByProfile.TryGetValue(profileId, out var cached))
        {
            return cached;
        }

        var spec = new Repositories.Specifications.PantryItemsByProfileSpec(profileId);
        var items = await _pantryRepository.FindAsync(spec);
        var list = items.ToList();
        _pantryCacheByProfile[profileId] = list;
        return list;
    }

    public async Task<SanitizedOcrItem> SanitiseAsync(string rawName, decimal? rawPrice, string? profileId)
    {
        // 1. Pré-processamento
        var cleanName = rawName.Trim().ToLowerInvariant();
        double parsedQuantity = 1.0;
        string parsedUnit = "un";
        bool requiresManualReview = false;

        // 2. Motor de Expressões Regulares
        var match = QuantityUnitRegex.Match(cleanName);

        if (match.Success)
        {
            cleanName = match.Groups[1].Value.Trim();
            var rawValue = match.Groups[2].Value.Replace(',', '.');
            var rawUnit = match.Groups[3].Value.ToLowerInvariant();

            if (double.TryParse(rawValue, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var parsedValue))
            {
                // 3. Normalização de Grandezas
                if (rawUnit == "kg")
                {
                    parsedQuantity = parsedValue * 1000.0;
                    parsedUnit = "g";
                }
                else if (rawUnit == "l")
                {
                    parsedQuantity = parsedValue * 1000.0;
                    parsedUnit = "ml";
                }
                else if (rawUnit == "g")
                {
                    parsedQuantity = parsedValue;
                    parsedUnit = "g";
                }
                else if (rawUnit == "ml")
                {
                    parsedQuantity = parsedValue;
                    parsedUnit = "ml";
                }
                else
                {
                    parsedQuantity = parsedValue;
                    parsedUnit = rawUnit;
                }
            }
            else
            {
                requiresManualReview = true;
            }
        }
        else
        {
            var revMatch = TrailingNumberRegex.Match(cleanName);
            if (revMatch.Success)
            {
                cleanName = revMatch.Groups[1].Value.Trim();
                var rawValue = revMatch.Groups[2].Value.Replace(',', '.');
                if (double.TryParse(rawValue, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var parsedValue))
                {
                    parsedQuantity = parsedValue;
                    parsedUnit = "un";
                }
            }
        }

        // 4. Resolução de Entidades (Aliases/Matching)
        if (!string.IsNullOrEmpty(profileId))
        {
            var pantryItems = await GetPantryItemsAsync(profileId);

            var matchedItem = pantryItems.FirstOrDefault(p => p.Name.ToLowerInvariant().Trim() == cleanName)
                ?? pantryItems.FirstOrDefault(p => p.MatchPatterns != null && p.MatchPatterns.Any(pat => pat.ToLowerInvariant().Trim() == cleanName));

            if (matchedItem != null)
            {
                cleanName = matchedItem.Name;
                parsedUnit = matchedItem.Unit;
            }
        }

        // 5. Tratamento de Falhas (Fallback)
        if (parsedQuantity <= 0 || string.IsNullOrEmpty(parsedUnit))
        {
            parsedQuantity = 1.0;
            parsedUnit = "un";
            requiresManualReview = true;
        }

        return new SanitizedOcrItem
        {
            Name = cleanName,
            Quantity = parsedQuantity,
            Unit = parsedUnit,
            Price = rawPrice,
            RequiresManualReview = requiresManualReview
        };
    }
}
