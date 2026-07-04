using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;

namespace HomeSync.Api.Services;

public class OcrSanitizerService : IOcrSanitizerService
{
    private readonly IRepository<PantryItem> _pantryRepository;

    public OcrSanitizerService(IRepository<PantryItem> pantryRepository)
    {
        _pantryRepository = pantryRepository;
    }

    public async Task<SanitizedOcrItem> SanitiseAsync(string rawName, decimal? rawPrice, string? profileId)
    {
        // 1. Pré-processamento
        var cleanName = rawName.Trim().ToLowerInvariant();
        double parsedQuantity = 1.0;
        string parsedUnit = "un";
        bool requiresManualReview = false;

        // 2. Motor de Expressões Regulares
        var regex = new Regex(@"^(.*?)\s+(\d+(?:[\.,]\d+)?)\s*(kg|g|l|ml|un)$", RegexOptions.IgnoreCase);
        var match = regex.Match(cleanName);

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
            var reverseRegex = new Regex(@"^(.*?)\s+(\d+(?:[\.,]\d+)?)$");
            var revMatch = reverseRegex.Match(cleanName);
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
            var spec = new Repositories.Specifications.PantryItemsByProfileSpec(profileId);
            var pantryItems = await _pantryRepository.FindAsync(spec);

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
